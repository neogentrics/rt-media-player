using System.Buffers.Binary;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>One part of a program chain: where it is in its video file, and what follows it.</summary>
/// <param name="Still">Seconds its last picture is held; 255 holds it until something is chosen.</param>
/// <param name="Command">The command run when it ends, counted from 1; 0 for none.</param>
/// <param name="OtherAngle">A second or later camera angle of the moment before, which isn't played.</param>
public sealed record DvdPart(long FirstSector, long LastSector, TimeSpan Length, int Still, int Command, bool OtherAngle);

/// <summary>
/// A "program chain": what a DVD plays in one go (a menu, a video, or nothing at all), with the
/// commands run before and after it.
/// </summary>
public sealed record DvdChain
{
    public IReadOnlyList<ulong> Before { get; init; } = [];
    public IReadOnlyList<ulong> After { get; init; } = [];
    public IReadOnlyList<ulong> PartCommands { get; init; } = [];

    /// <summary>The part each program (chapter) starts at, counted from 1.</summary>
    public IReadOnlyList<int> Programs { get; init; } = [];

    public IReadOnlyList<DvdPart> Parts { get; init; } = [];
    public int Still { get; init; }
    public int Next { get; init; }
    public int Previous { get; init; }
    public int Up { get; init; }

    /// <summary>The sixteen colours of its pictures over the video, as 0xRRGGBB.</summary>
    public IReadOnlyList<int> Palette { get; init; } = [];

    /// <summary>For each of the disc's sound tracks, its stream inside the video, or -1.</summary>
    public IReadOnlyList<int> Sound { get; init; } = [];

    /// <summary>For each subtitle track, its stream for a plain and for a wide picture, or -1.</summary>
    public IReadOnlyList<(int Plain, int Wide)> Subtitles { get; init; } = [];
}

/// <summary>A video as the disc's list of titles names it.</summary>
public sealed record DvdTitleEntry(int Number, int TitleSet, int InSet);

/// <summary>Where a chapter starts.</summary>
public sealed record DvdChapter(int Chain, int Program);

/// <summary>
/// Everything a DVD's index says about moving around it: the first thing to play, the menus, the
/// videos' program chains and their chapters. Written from public descriptions of the format; no
/// DVD library is used. Nothing on a disc is trusted: what can't be read is simply not there.
/// </summary>
public sealed class DvdStructure
{
    private const int MostChains = 1000;

    private readonly Dictionary<int, TitleSetFile?> _sets = [];
    private readonly byte[] _manager;

    private DvdStructure(string folder, byte[] manager)
    {
        Folder = folder;
        _manager = manager;
    }

    public string Folder { get; }

    public IReadOnlyList<DvdTitleEntry> Titles { get; private set; } = [];

    /// <summary>What the disc asks to be played first, when it is put in.</summary>
    public DvdChain? FirstPlay { get; private set; }

    public static DvdStructure? Read(string path)
    {
        try
        {
            var folder = DvdDisc.VideoFolder(path);
            if (folder is null || DvdDisc.FindFile(folder, "VIDEO_TS.IFO") is not { } index) return null;
            var manager = DvdDisc.Load(index, "DVDVIDEO-VMG");
            var disc = new DvdStructure(folder, manager);

            var titles = new List<DvdTitleEntry>();
            var table = Sector(manager, 0xC4);
            for (var i = 0; table > 0 && i < Math.Min(Word(manager, table), 99); i++)
            {
                var entry = table + 8 + i * 12;
                titles.Add(new DvdTitleEntry(i + 1, manager[entry + 6], manager[entry + 7]));
            }
            disc.Titles = titles;

            var first = checked((int)Long(manager, 0x84));
            if (first > 0) disc.FirstPlay = Try(() => Chain(manager, first));
            return disc;
        }
        catch (Exception error) when (DvdDisc.IsBadData(error)) { return null; }
    }

    /// <summary>The disc has at least one menu with something to show.</summary>
    public bool HasMenus(string language = "en") =>
        Shows(0, language, 2) || Titles.Select(t => t.TitleSet).Distinct().Any(set => Shows(set, language, 3));

    private bool Shows(int titleSet, string language, int kind) =>
        MenuEntry(titleSet, language, kind) is > 0 and var number && Menu(titleSet, language, number) is { Parts.Count: > 0 };

    /// <summary>A video file of the disc by its name, or null. Title set 0 is the disc's own menus.</summary>
    public static string MenuVideo(int titleSet) => titleSet == 0 ? "VIDEO_TS.VOB" : $"VTS_{titleSet:00}_0.VOB";

    /// <summary>A menu's program chain. Title set 0 holds the disc's title menu.</summary>
    public DvdChain? Menu(int titleSet, string language, int number) =>
        MenuList(titleSet, language) is { } list ? Try(() => Listed(list.Data, list.At, number)) : null;

    /// <summary>The number of the chain a menu of one kind starts at (2 title, 3 root, 4 subtitles,
    /// 5 sound, 6 angle, 7 chapters), or 0.</summary>
    public int MenuEntry(int titleSet, string language, int kind)
    {
        if (MenuList(titleSet, language) is not { } list) return 0;
        try
        {
            var (data, at) = list;
            for (var i = 0; i < Math.Min(Word(data, at), MostChains); i++)
            {
                var category = data[at + 8 + i * 8];
                if (category >= 0x80 && (category & 0x0F) == kind) return i + 1;
            }
        }
        catch (Exception error) when (DvdDisc.IsBadData(error)) { }
        return 0;
    }

    /// <summary>A video's program chain in a title set.</summary>
    public DvdChain? Video(int titleSet, int number)
    {
        if (Set(titleSet) is not { } set) return null;
        return Try(() =>
        {
            var table = Sector(set.Data, 0xCC);
            return table > 0 ? Listed(set.Data, table, number) : null;
        });
    }

    /// <summary>The chapters of a title, by its number inside its title set.</summary>
    public IReadOnlyList<DvdChapter> Chapters(int titleSet, int inSet)
    {
        if (Set(titleSet) is not { } set) return [];
        var found = new List<DvdChapter>();
        try
        {
            var data = set.Data;
            var table = Sector(data, 0xC8);
            var count = Word(data, table);
            if (table == 0 || inSet < 1 || inSet > count) return found;
            var from = checked((int)Long(data, table + 8 + (inSet - 1) * 4));
            var to = inSet < count ? checked((int)Long(data, table + 8 + inSet * 4)) : checked((int)Long(data, table + 4) + 1);
            for (var at = from; at + 4 <= to && found.Count < MostChains; at += 4)
                found.Add(new DvdChapter(Word(data, table + at), Word(data, table + at + 2)));
        }
        catch (Exception error) when (DvdDisc.IsBadData(error)) { }
        return found;
    }

    /// <summary>The index of a title set, for reading a video's languages and time map.</summary>
    internal byte[]? Index(int titleSet) => Set(titleSet)?.Data;

    private sealed record TitleSetFile(byte[] Data);

    private TitleSetFile? Set(int titleSet)
    {
        if (titleSet is < 1 or > 99) return null;
        if (!_sets.TryGetValue(titleSet, out var set))
            _sets[titleSet] = set = Try(() => DvdDisc.FindFile(Folder, $"VTS_{titleSet:00}_0.IFO") is { } file
                ? new TitleSetFile(DvdDisc.Load(file, "DVDVIDEO-VTS")) : null);
        return set;
    }

    // The list of a set's menus in one language, or in the disc's first where it lacks that one.
    private (byte[] Data, int At)? MenuList(int titleSet, string language)
    {
        var data = titleSet == 0 ? _manager : Set(titleSet)?.Data;
        if (data is null) return null;
        try
        {
            var table = Sector(data, titleSet == 0 ? 0xC8 : 0xD0);
            if (table == 0) return null;
            var count = Math.Min(Word(data, table), 99);
            if (count == 0) return null;
            var mine = 0;
            for (var i = 0; i < count; i++)
                if (language.Length == 2 && data[table + 8 + i * 8] == language[0] && data[table + 9 + i * 8] == language[1])
                {
                    mine = i;
                    break;
                }
            return (data, table + checked((int)Long(data, table + 12 + mine * 8)));
        }
        catch (Exception error) when (DvdDisc.IsBadData(error)) { return null; }
    }

    // One chain out of a list of them: a count, then eight bytes for each.
    private static DvdChain? Listed(byte[] data, int list, int number) =>
        number < 1 || number > Word(data, list) ? null : Chain(data, list + checked((int)Long(data, list + 12 + (number - 1) * 8)));

    internal static DvdChain Chain(byte[] data, int at)
    {
        int programs = data[at + 2], parts = data[at + 3];
        var chain = new DvdChain
        {
            Still = data[at + 0xA2],
            Next = Word(data, at + 0x9C),
            Previous = Word(data, at + 0x9E),
            Up = Word(data, at + 0xA0),
            Palette = [.. Enumerable.Range(0, 16).Select(i => Colour(data[at + 0xA5 + i * 4], data[at + 0xA6 + i * 4], data[at + 0xA7 + i * 4]))],
            Sound = [.. Enumerable.Range(0, 8).Select(i => data[at + 0x0C + i * 2] is var b && b >= 0x80 ? b & 7 : -1)],
            Subtitles = [.. Enumerable.Range(0, 32).Select(i => data[at + 0x1C + i * 4] is var b && b >= 0x80
                ? (b & 0x1F, data[at + 0x1D + i * 4] & 0x1F) : (-1, -1))],
        };

        var commands = Word(data, at + 0xE4);
        if (commands != 0)
        {
            var table = at + commands;
            int before = Word(data, table), after = Word(data, table + 2), each = Word(data, table + 4);
            if (before + after + each > 255) throw new InvalidDataException("Too many commands.");
            var next = table + 8;
            ulong[] Take(int count)
            {
                var taken = new ulong[count];
                for (var i = 0; i < count; i++, next += 8)
                    taken[i] = BinaryPrimitives.ReadUInt64BigEndian(data.AsSpan(next, 8));
                return taken;
            }
            chain = chain with { Before = Take(before), After = Take(after), PartCommands = Take(each) };
        }

        if (parts == 0) return chain;
        var map = at + Word(data, at + 0xE6);
        var playback = at + Word(data, at + 0xE8);
        var list = new DvdPart[parts];
        for (var i = 0; i < parts; i++)
        {
            var part = playback + i * 24;
            long from = Long(data, part + 8), to = Long(data, part + 20);
            if (to < from) throw new InvalidDataException("A part ends before it starts.");
            var otherAngle = (data[part] >> 4 & 3) == 1 && data[part] >> 6 > 1;
            list[i] = new DvdPart(from, to, DvdDisc.Time(data, part + 4), data[part + 2], data[part + 3], otherAngle);
        }
        return chain with
        {
            Parts = list,
            Programs = [.. Enumerable.Range(0, programs).Select(i => (int)data[map + i]).Where(p => p >= 1 && p <= parts)]
        };
    }

    // The disc keeps colours as television does: brightness and two colour differences.
    internal static int Colour(int y, int cr, int cb)
    {
        int c = 298 * (y - 16), d = cb - 128, e = cr - 128;
        static int Byte(int value) => Math.Clamp((value + 128) >> 8, 0, 255);
        return Byte(c + 409 * e) << 16 | Byte(c - 100 * d - 208 * e) << 8 | Byte(c + 516 * d);
    }

    private static T? Try<T>(Func<T?> read) where T : class
    {
        try { return read(); }
        catch (Exception error) when (DvdDisc.IsBadData(error)) { return null; }
    }

    private static int Word(byte[] data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(at, 2));
    private static long Long(byte[] data, int at) => BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at, 4));
    private static int Sector(byte[] data, int at) => checked((int)(Long(data, at) * DvdDisc.SectorSize));
}
