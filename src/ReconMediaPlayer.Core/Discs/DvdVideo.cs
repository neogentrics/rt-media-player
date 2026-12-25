using System.Buffers.Binary;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>One piece of a title: a run of 2048-byte sectors in its title set's VOB files, and how long it plays.</summary>
public sealed record DvdCell(long FirstSector, long LastSector, TimeSpan Length)
{
    public long Sectors => LastSector - FirstSector + 1;
}

/// <summary>A video on a DVD. Audio and subtitle entries are two-letter language codes, empty when the disc gives none.</summary>
public sealed record DvdTitle(int Number, int TitleSet, TimeSpan Length, IReadOnlyList<TimeSpan> Chapters,
    IReadOnlyList<DvdCell> Cells, IReadOnlyList<string> Audio, IReadOnlyList<string> Subtitles)
{
    public long Sectors => Cells.Sum(cell => cell.Sectors);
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

    private static bool IsBadData(Exception error) =>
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

    private static byte[] Load(string path, string magic)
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
            Languages(ifo, 0x202, 0x204, 8, 8), Languages(ifo, 0x254, 0x256, 6, 32));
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

    // Hours, minutes, seconds and frames, each written as two decimal digits; the frame byte's
    // top two bits give the frame rate.
    private static TimeSpan Time(byte[] data, int at)
    {
        static int Digits(int value) => (value >> 4) * 10 + (value & 15);
        var rate = data[at + 3] >> 6 == 1 ? 25.0 : 30000.0 / 1001;
        return new TimeSpan(Digits(data[at]), Digits(data[at + 1]), Digits(data[at + 2]))
            + TimeSpan.FromSeconds(Digits(data[at + 3] & 0x3F) / rate);
    }
}

/// <summary>A title's parts read as one file, across the VOB files the disc splits it into.</summary>
public sealed class DvdTitleStream : Stream
{
    private readonly List<(long Start, long Length)> _runs = [];
    private readonly List<(long Start, long Length, string Path)> _files = [];
    private FileStream? _open;
    private long _position;

    public DvdTitleStream(DvdDisc disc, DvdTitle title)
    {
        long start = 0;
        for (var part = 1; part <= 9; part++)
        {
            if (DvdDisc.FindFile(disc.Folder, $"VTS_{title.TitleSet:00}_{part}.VOB") is not { } path) break;
            var size = new FileInfo(path).Length;
            _files.Add((start, size, path));
            start += size;
        }
        if (_files.Count == 0) throw new FileNotFoundException("The video's files are not on the disc.");

        foreach (var cell in title.Cells)
        {
            var from = cell.FirstSector * DvdDisc.SectorSize;
            var length = Math.Min(cell.Sectors * DvdDisc.SectorSize, start - from);
            if (length <= 0) continue;
            _runs.Add((from, length));
            Total += length;
        }
    }

    private long Total { get; }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override long Length => Total;

    public override long Position
    {
        get => _position;
        set => _position = Math.Clamp(value, 0, Total);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var at = _position;
        foreach (var run in _runs)
        {
            if (at >= run.Length) { at -= run.Length; continue; }
            var from = run.Start + at;
            var file = _files.Last(f => f.Start <= from);
            var wanted = (int)Math.Min(count, Math.Min(run.Length - at, file.Start + file.Length - from));
            if (_open?.Name != file.Path)
            {
                _open?.Dispose();
                _open = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024);
            }
            _open.Position = from - file.Start;
            var read = _open.Read(buffer, offset, wanted);
            _position += read;
            return read;
        }
        return 0;
    }

    public override long Seek(long offset, SeekOrigin origin) =>
        Position = origin switch { SeekOrigin.Begin => offset, SeekOrigin.Current => _position + offset, _ => Total + offset };

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) _open?.Dispose();
        base.Dispose(disposing);
    }
}
