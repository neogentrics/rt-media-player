using System.Buffers.Binary;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>One piece of a title: a run of 2048-byte sectors in its title set's VOB files, and how long it plays.</summary>
public sealed record DvdCell(long FirstSector, long LastSector, TimeSpan Length)
{
    public long Sectors => LastSector - FirstSector + 1;
}

/// <summary>A video on a DVD. Audio and subtitle entries are two-letter language codes, empty when the
/// disc gives none, each at the number of its stream inside the video.</summary>
public sealed record DvdTitle(int Number, int TitleSet, TimeSpan Length, IReadOnlyList<TimeSpan> Chapters,
    IReadOnlyList<DvdCell> Cells, IReadOnlyList<string> Audio, IReadOnlyList<string> Subtitles)
{
    public long Sectors => Cells.Sum(cell => cell.Sectors);

    /// <summary>Where each known moment is in the title read as one file: from the start of each part,
    /// and from the disc's time map where it has one. In order of both.</summary>
    public IReadOnlyList<(long Sector, TimeSpan Time)> Marks { get; init; } = [];

    /// <summary>The one file the video is in, for a menu; null for a video, which is in the title
    /// set's numbered files.</summary>
    public string? VobName { get; init; }

    /// <summary>The time at a place in the file, given as a part of the whole from 0 to 1.</summary>
    public TimeSpan TimeAt(double fraction)
    {
        var sector = Math.Clamp(fraction, 0, 1) * Sectors;
        var (from, to) = Around(mark => mark.Sector <= sector);
        var part = to.Sector > from.Sector ? (sector - from.Sector) / (to.Sector - from.Sector) : 0;
        return from.Time + (to.Time - from.Time) * Math.Clamp(part, 0, 1);
    }

    /// <summary>Where a time is in the file, as a part of the whole from 0 to 1.</summary>
    public double FractionAt(TimeSpan time)
    {
        if (Sectors <= 0) return 0;
        var (from, to) = Around(mark => mark.Time <= time);
        var part = to.Time > from.Time ? (time - from.Time) / (to.Time - from.Time) : 0;
        return (from.Sector + (to.Sector - from.Sector) * Math.Clamp(part, 0, 1)) / Sectors;
    }

    // The mark at or before what is looked for, and the one after it.
    private ((long Sector, TimeSpan Time) From, (long Sector, TimeSpan Time) To) Around(Func<(long Sector, TimeSpan Time), bool> before)
    {
        var marks = Marks.Count > 0 ? Marks : [(0L, TimeSpan.Zero), (Sectors, Length)];
        var next = 1;
        while (next < marks.Count - 1 && before(marks[next])) next++;
        return (marks[next - 1], marks[next]);
    }
}

/// <summary>
/// Reads a DVD's own index (the IFO files) to find its videos, their parts and their chapters.
/// Written from public descriptions of the format; no DVD library is used, and nothing here
/// touches copy protection.
/// </summary>
public sealed record DvdDisc(string Folder, IReadOnlyList<DvdTitle> Titles)
{
    public const int SectorSize = 2048;

    /// <summary>The longest video, which on a film disc is the film.</summary>
    public DvdTitle Main => Titles.MaxBy(title => title.Length)!;

    /// <summary>Reads the disc at a drive, a folder holding VIDEO_TS, or a VIDEO_TS folder. Null when
    /// there is no readable DVD video there: a damaged or odd disc is never an error to the caller.</summary>
    public static DvdDisc? Read(string path)
    {
        try
        {
            var folder = VideoFolder(path);
            if (folder is null || FindFile(folder, "VIDEO_TS.IFO") is not { } index) return null;
            var titles = new List<DvdTitle>();
            var vmg = Load(index, "DVDVIDEO-VMG");
            var table = Sector(vmg, 0xC4);
            var sets = new Dictionary<int, byte[]?>();
            for (var i = 0; i < Word(vmg, table); i++)
            {
                var entry = table + 8 + i * 12;
                int set = vmg[entry + 6], inSet = vmg[entry + 7];
                if (!sets.TryGetValue(set, out var ifo))
                    sets[set] = ifo = FindFile(folder, $"VTS_{set:00}_0.IFO") is { } file ? Load(file, "DVDVIDEO-VTS") : null;
                // One title that can't be read doesn't hide the others.
                try { if (ifo is not null && Title(ifo, i + 1, set, inSet) is { } title) titles.Add(title); }
                catch (Exception error) when (IsBadData(error)) { }
            }
            return titles.Count == 0 ? null : new DvdDisc(folder, titles);
        }
        catch (Exception error) when (IsBadData(error)) { return null; }
    }

    /// <summary>A stretch of a disc with menus, as a video to play: its parts, chapters and tracks.</summary>
    internal static DvdTitle Stretch(DvdStructure disc, DvdScene scene)
    {
        var cells = scene.Parts.Select(part => new DvdCell(part.FirstSector, part.LastSector, part.Length)).ToList();
        var length = cells.Aggregate(TimeSpan.Zero, (sum, cell) => sum + cell.Length);
        if (scene.IsMenu)
            return new DvdTitle(0, scene.TitleSet, length, [], cells, [], []) { VobName = DvdStructure.MenuVideo(scene.TitleSet) };

        var chapters = new List<TimeSpan>();
        foreach (var program in scene.Chain.Programs.Where(p => p >= scene.FirstPart && p <= scene.LastPart))
            chapters.Add(scene.Chain.Parts.Skip(scene.FirstPart - 1).Take(program - scene.FirstPart)
                .Where(part => !part.OtherAngle).Aggregate(TimeSpan.Zero, (sum, part) => sum + part.Length));

        string[] sound = [], subtitles = [];
        var map = new List<(long Sector, TimeSpan Time)>();
        if (disc.Index(scene.TitleSet) is { } ifo)
        {
            try
            {
                sound = ByStream(Languages(ifo, 0x202, 0x204, 8, 8),
                    i => scene.Chain.Sound.Count > i && scene.Chain.Sound[i] >= 0 ? [scene.Chain.Sound[i]] : []);
                subtitles = ByStream(Languages(ifo, 0x254, 0x256, 6, 32),
                    i => scene.Chain.Subtitles.Count > i && scene.Chain.Subtitles[i].Plain >= 0
                        ? [scene.Chain.Subtitles[i].Plain, scene.Chain.Subtitles[i].Wide] : []);
            }
            catch (Exception error) when (IsBadData(error)) { }
            // The time map covers a whole chain, so it only fits a stretch that is all of it.
            if (scene.FirstPart == 1 && scene.LastPart == scene.Chain.Parts.Count) map = TimeMap(ifo, scene.ChainNumber);
        }
        return new DvdTitle(scene.Title, scene.TitleSet, length, chapters, cells, sound, subtitles) { Marks = Marks(cells, length, map) };
    }

    internal static bool IsBadData(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or IndexOutOfRangeException or OverflowException;

    public static string? VideoFolder(string path)
    {
        if (!Directory.Exists(path)) return null;
        if (FindFile(path, "VIDEO_TS.IFO") is not null) return path;
        return Directory.EnumerateDirectories(path)
            .FirstOrDefault(dir => string.Equals(Path.GetFileName(dir), "VIDEO_TS", StringComparison.OrdinalIgnoreCase));
    }

    // Discs mounted on Linux can show their names in lower case.
    internal static string? FindFile(string folder, string name) =>
        Directory.EnumerateFiles(folder).FirstOrDefault(file => string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase));

    internal static byte[] Load(string path, string magic)
    {
        using var file = File.OpenRead(path);
        // A real index is some tens of kilobytes; refuse one that could only be damage.
        if (file.Length is < SectorSize or > 8 * 1024 * 1024) throw new InvalidDataException("Not a DVD index.");
        var data = new byte[file.Length];
        file.ReadExactly(data);
        if (!data.AsSpan(0, magic.Length).SequenceEqual(System.Text.Encoding.ASCII.GetBytes(magic)))
            throw new InvalidDataException("Not a DVD index.");
        return data;
    }

    private static int Word(byte[] data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(at, 2));
    private static long Long(byte[] data, int at) => BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at, 4));
    private static int Offset(byte[] data, int at) => checked((int)Long(data, at));
    private static int Sector(byte[] data, int at) => checked((int)(Long(data, at) * SectorSize));

    private static DvdTitle? Title(byte[] ifo, int number, int set, int inSet)
    {
        var parts = Sector(ifo, 0xC8);
        if (inSet < 1 || inSet > Word(ifo, parts)) return null;
        var first = parts + Offset(ifo, parts + 8 + (inSet - 1) * 4);
        var chain = Word(ifo, first);

        var chains = Sector(ifo, 0xCC);
        if (chain < 1 || chain > Word(ifo, chains)) return null;
        var pgc = chains + Offset(ifo, chains + 8 + (chain - 1) * 8 + 4);
        int programs = ifo[pgc + 2], cellCount = ifo[pgc + 3];
        if (cellCount == 0) return null;
        var programMap = pgc + Word(ifo, pgc + 0xE6);
        var playback = pgc + Word(ifo, pgc + 0xE8);

        var cells = new List<DvdCell>();
        var starts = new TimeSpan[cellCount];
        var length = TimeSpan.Zero;
        for (var i = 0; i < cellCount; i++)
        {
            var cell = playback + i * 24;
            starts[i] = length;
            // Of the camera angles of one moment, only the first is played.
            var inAngleBlock = (ifo[cell] >> 4 & 3) == 1;
            if (inAngleBlock && ifo[cell] >> 6 > 1) continue;
            long from = Long(ifo, cell + 8), to = Long(ifo, cell + 20);
            if (to < from) return null;
            var time = Time(ifo, cell + 4);
            cells.Add(new DvdCell(from, to, time));
            length += time;
        }

        var chapters = new List<TimeSpan>();
        for (var i = 0; i < programs; i++)
        {
            var entryCell = ifo[programMap + i];
            if (entryCell >= 1 && entryCell <= cellCount) chapters.Add(starts[entryCell - 1]);
        }

        return new DvdTitle(number, set, length, chapters, cells,
            ByStream(Languages(ifo, 0x202, 0x204, 8, 8), i => ifo[pgc + 0x0C + i * 2] is var b && b >= 0x80 ? [b & 7] : []),
            // A subtitle track can have a different stream for each shape of screen.
            ByStream(Languages(ifo, 0x254, 0x256, 6, 32), i => ifo[pgc + 0x1C + i * 4] >= 0x80
                ? [.. Enumerable.Range(0, 4).Select(n => ifo[pgc + 0x1C + i * 4 + n] & 0x1F)] : []))
        {
            Marks = Marks(cells, length, TimeMap(ifo, chain))
        };
    }

    // The disc's own list of where every few seconds begin: sector in the title set's files.
    private static List<(long Sector, TimeSpan Time)> TimeMap(byte[] ifo, int chain)
    {
        var map = new List<(long, TimeSpan)>();
        try
        {
            var table = Sector(ifo, 0xD4);
            if (table == 0 || chain > Word(ifo, table)) return map;
            var mine = table + Offset(ifo, table + 8 + (chain - 1) * 4);
            var seconds = ifo[mine];
            if (seconds == 0) return map;
            for (var i = 0; i < Word(ifo, mine + 2); i++)
                map.Add((Long(ifo, mine + 4 + i * 4) & 0x7FFFFFFF, TimeSpan.FromSeconds((i + 1) * seconds)));
        }
        // The map only makes the clock more exact: without it the parts' own lengths are used.
        catch (Exception error) when (IsBadData(error)) { map.Clear(); }
        return map;
    }

    private static List<(long Sector, TimeSpan Time)> Marks(List<DvdCell> cells, TimeSpan length, List<(long Sector, TimeSpan Time)> map)
    {
        var marks = new List<(long Sector, TimeSpan Time)>();
        long before = 0;
        var time = TimeSpan.Zero;
        var next = 0;
        foreach (var cell in cells)
        {
            marks.Add((before, time));
            var end = time + cell.Length;
            for (; next < map.Count && map[next].Time < end; next++)
            {
                var at = before + map[next].Sector - cell.FirstSector;
                // One that doesn't fall inside its part, or goes backwards, is left out.
                if (map[next].Time > time && map[next].Sector >= cell.FirstSector && map[next].Sector <= cell.LastSector && at >= marks[^1].Sector)
                    marks.Add((at, map[next].Time));
            }
            before += cell.Sectors;
            time = end;
        }
        marks.Add((before, length));
        return marks;
    }

    private static string[] Languages(byte[] ifo, int countAt, int first, int size, int most)
    {
        var result = new string[Math.Min(Word(ifo, countAt), most)];
        for (var i = 0; i < result.Length; i++)
        {
            char a = (char)ifo[first + i * size + 2], b = (char)ifo[first + i * size + 3];
            result[i] = char.IsAsciiLetter(a) && char.IsAsciiLetter(b) ? $"{a}{b}" : "";
        }
        return result;
    }

    // The chain of parts says which stream inside the video each of the disc's tracks is. Where it
    // says nothing, they are taken to be in the same order.
    private static string[] ByStream(string[] tracks, Func<int, int[]> streams)
    {
        var result = new List<string>();
        for (var i = 0; i < tracks.Length; i++)
        {
            var mine = streams(i);
            foreach (var stream in mine.Length > 0 ? mine : [i])
            {
                while (result.Count <= stream) result.Add("");
                if (result[stream].Length == 0) result[stream] = tracks[i];
            }
        }
        return [.. result];
    }

    // Hours, minutes, seconds and frames, each written as two decimal digits; the frame byte's
    // top two bits give the frame rate.
    internal static TimeSpan Time(byte[] data, int at)
    {
        static int Digits(int value) => (value >> 4) * 10 + (value & 15);
        var rate = data[at + 3] >> 6 == 1 ? 25.0 : 30000.0 / 1001;
        return new TimeSpan(Digits(data[at]), Digits(data[at + 1]), Digits(data[at + 2]))
            + TimeSpan.FromSeconds(Digits(data[at + 3] & 0x3F) / rate);
    }
}

/// <summary>
/// A title's parts read as one file, across the VOB files the disc splits it into. The disc is
/// first read when the engine first asks for something, on the engine's own thread, so a slow or
/// worn disc doesn't stop the window.
/// </summary>
public sealed class DvdTitleStream : Stream
{
    private readonly List<(long Start, long Length)> _runs = [];
    private readonly List<(long Start, long Length, string Path)> _files = [];
    private readonly Func<(DvdDisc Disc, DvdTitle Title)?> _find;
    private readonly object _opening = new();
    private FileStream? _open;
    private long _position, _total;
    private bool _looked;
    private volatile DvdTitle? _title;
    private volatile bool _cantPlay;
    private volatile int[] _sound = [], _subtitles = [];

    public DvdTitleStream(DvdDisc disc, DvdTitle title) : this(() => (disc, title)) { }

    internal DvdTitleStream(string folder, DvdTitle title) : this(new DvdDisc(folder, [title]), title) { }

    public DvdTitleStream(string root, int title) : this(() =>
        DvdDisc.Read(root) is { } disc && disc.Titles.FirstOrDefault(t => t.Number == title) is { } found ? (disc, found) : null) { }

    private DvdTitleStream(Func<(DvdDisc, DvdTitle)?> find) => _find = find;

    /// <summary>The video being read, once the disc has been looked at; null before, or if it can't be.</summary>
    public DvdTitle? Title => _title;

    /// <summary>The disc couldn't be read, or what is on it is scrambled by copy protection, which
    /// this player does not undo. It is only to be told apart from a video that played to its end.</summary>
    public bool CantPlay => _cantPlay;

    /// <summary>The numbers of the sound and subtitle streams met so far in the video, in the order
    /// they were met, which is the order the engine lists them in.</summary>
    public IReadOnlyList<int> SoundStreams => _sound;
    public IReadOnlyList<int> SubtitleStreams => _subtitles;

    private void EnsureOpen()
    {
        lock (_opening)
        {
            if (_looked) return;
            _looked = true;
            try
            {
                if (_find() is not { } found)
                {
                    _cantPlay = true;
                    return;
                }
                var (disc, title) = found;
                long start = 0;
                var names = title.VobName is { } one ? [one] : Enumerable.Range(1, 9).Select(n => $"VTS_{title.TitleSet:00}_{n}.VOB");
                foreach (var name in names)
                {
                    if (DvdDisc.FindFile(disc.Folder, name) is not { } path) break;
                    var size = new FileInfo(path).Length;
                    _files.Add((start, size, path));
                    start += size;
                }
                foreach (var cell in title.Cells)
                {
                    var from = cell.FirstSector * DvdDisc.SectorSize;
                    var length = Math.Min(cell.Sectors * DvdDisc.SectorSize, start - from);
                    if (length <= 0) continue;
                    _runs.Add((from, length));
                    _total += length;
                }
                _title = title;
                if (_total == 0) _cantPlay = true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                _cantPlay = true;
            }
        }
    }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
            EnsureOpen();
            return _total;
        }
    }

    public override long Position
    {
        get => _position;
        set => _position = Math.Clamp(value, 0, Length);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        EnsureOpen();
        if (_cantPlay) return 0;
        var at = _position;
        foreach (var run in _runs)
        {
            if (at >= run.Length) { at -= run.Length; continue; }
            var from = run.Start + at;
            var file = _files.Last(f => f.Start <= from);
            var wanted = (int)Math.Min(count, Math.Min(run.Length - at, file.Start + file.Length - from));
            int read;
            try
            {
                if (_open?.Name != file.Path)
                {
                    _open?.Dispose();
                    _open = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024);
                }
                _open.Position = from - file.Start;
                read = _open.Read(buffer, offset, wanted);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Windows refuses to read a protected sector at all.
                _cantPlay = true;
                return 0;
            }
            // Where the system hands the sectors over still scrambled, they say so themselves.
            var sector = (int)((DvdDisc.SectorSize - from % DvdDisc.SectorSize) % DvdDisc.SectorSize);
            for (; sector + 64 <= read; sector += DvdDisc.SectorSize)
            {
                var data = buffer.AsSpan(offset + sector, Math.Min(DvdDisc.SectorSize, read - sector));
                if (IsScrambled(data))
                {
                    _cantPlay = true;
                    return 0;
                }
                Note(data);
            }
            _position += read;
            return read;
        }
        return 0;
    }

    // A sector is a "pack" header, sometimes a system header, then a packet of sound or picture.
    // Where that packet starts, or -1.
    private static int Packet(ReadOnlySpan<byte> sector)
    {
        if (!sector.StartsWith<byte>([0, 0, 1, 0xBA]) || (sector[4] & 0xC0) != 0x40) return -1;
        var at = 14 + (sector[13] & 7);
        if (at + 6 <= sector.Length && sector[at..].StartsWith<byte>([0, 0, 1, 0xBB])) at += 6 + (sector[at + 4] << 8 | sector[at + 5]);
        return at + 9 <= sector.Length && sector[at..].StartsWith<byte>([0, 0, 1]) ? at : -1;
    }

    // The packet's flags say whether its contents are scrambled.
    internal static bool IsScrambled(ReadOnlySpan<byte> sector)
    {
        if (Packet(sector) is not (>= 0 and var at) || sector[at + 3] is not (0xBD or (>= 0xC0 and <= 0xEF))) return false;
        return (sector[at + 6] & 0xC0) == 0x80 && (sector[at + 6] & 0x30) != 0;
    }

    // Which sound or subtitle stream the sector carries. MPEG sound has its own packet numbers; the
    // other kinds share one, and say which they are in the first byte of what they carry.
    private void Note(ReadOnlySpan<byte> sector)
    {
        if (Packet(sector) is not (>= 0 and var at)) return;
        int id = sector[at + 3];
        if (id is >= 0xC0 and <= 0xC7) _sound = With(_sound, id - 0xC0);
        if (id != 0xBD) return;
        var data = at + 9 + sector[at + 8];
        if (data >= sector.Length) return;
        int kind = sector[data];
        if (kind is >= 0x80 and <= 0x8F or >= 0xA0 and <= 0xA7) _sound = With(_sound, kind & 7);
        else if (kind is >= 0x20 and <= 0x3F) _subtitles = With(_subtitles, kind - 0x20);

        static int[] With(int[] streams, int stream) => streams.Contains(stream) ? streams : [.. streams, stream];
    }

    public override long Seek(long offset, SeekOrigin origin) =>
        Position = origin switch { SeekOrigin.Begin => offset, SeekOrigin.Current => _position + offset, _ => Length + offset };

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) _open?.Dispose();
        base.Dispose(disposing);
    }
}
