using System.Buffers.Binary;

namespace ReconMediaPlayer.TestMedia;

/// <summary>Home-made DVD indexes, built byte by byte. No real disc's data is used.</summary>
public static class TestDvd
{
    private const int Sector = 2048;

    /// <summary>A part of a title: its first and last sector, how long it plays, and its angle marks.</summary>
    public sealed record Cell(int First, int Last, int Seconds, byte Kind = 0);

    /// <summary>Writes the index files into a VIDEO_TS folder, one title set for each list of parts,
    /// each with one title of one chapter a part.</summary>
    public static void Write(string videos, params Cell[][] titles)
    {
        Directory.CreateDirectory(videos);
        var index = new byte[Sector * 2];
        "DVDVIDEO-VMG"u8.CopyTo(index);
        Put32(index, 0xC4, 1);
        Put16(index, Sector, titles.Length);
        for (var t = 0; t < titles.Length; t++)
        {
            var entry = Sector + 8 + t * 12;
            index[entry + 6] = (byte)(t + 1);
            index[entry + 7] = 1;
            File.WriteAllBytes(Path.Combine(videos, $"VTS_{t + 1:00}_0.IFO"), TitleSet(titles[t]));
        }
        File.WriteAllBytes(Path.Combine(videos, "VIDEO_TS.IFO"), index);
    }

    /// <summary>Writes a time map for the first title set: the sector reached every so many seconds.</summary>
    public static void WriteTimeMap(string videos, byte everySeconds, params int[] sectors)
    {
        var path = Path.Combine(videos, "VTS_01_0.IFO");
        var ifo = new byte[Sector * 4];
        File.ReadAllBytes(path).AsSpan(0, Sector * 3).CopyTo(ifo);
        Put32(ifo, 0xD4, 3);
        var table = Sector * 3;
        Put16(ifo, table, 1);
        Put32(ifo, table + 8, 16);
        ifo[table + 16] = everySeconds;
        Put16(ifo, table + 18, sectors.Length);
        for (var i = 0; i < sectors.Length; i++) Put32(ifo, table + 20 + i * 4, sectors[i]);
        File.WriteAllBytes(path, ifo);
    }

    /// <summary>Says which stream inside the first title set's video each of its sound tracks is.</summary>
    public static void WriteSoundStreams(string videos, params int[] streams)
    {
        var path = Path.Combine(videos, "VTS_01_0.IFO");
        var ifo = File.ReadAllBytes(path);
        var pgc = Sector * 2 + 16;
        for (var i = 0; i < streams.Length; i++) ifo[pgc + 0x0C + i * 2] = (byte)(0x80 | streams[i]);
        File.WriteAllBytes(path, ifo);
    }

    private static byte[] TitleSet(Cell[] cells)
    {
        var ifo = new byte[Sector * 3];
        "DVDVIDEO-VTS"u8.CopyTo(ifo);
        Put32(ifo, 0xC8, 1);
        Put32(ifo, 0xCC, 2);
        Put16(ifo, 0x202, 2);
        "en"u8.CopyTo(ifo.AsSpan(0x206));
        "fr"u8.CopyTo(ifo.AsSpan(0x20E));
        Put16(ifo, 0x254, 1);
        "es"u8.CopyTo(ifo.AsSpan(0x258));

        Put16(ifo, Sector, 1);
        Put32(ifo, Sector + 8, 12);
        Put16(ifo, Sector + 12, 1);

        var chains = Sector * 2;
        Put16(ifo, chains, 1);
        Put32(ifo, chains + 12, 16);
        var pgc = chains + 16;
        ifo[pgc + 2] = (byte)cells.Length;
        ifo[pgc + 3] = (byte)cells.Length;
        const int map = 0xEC, playback = 0x100;
        Put16(ifo, pgc + 0xE6, map);
        Put16(ifo, pgc + 0xE8, playback);
        for (var i = 0; i < cells.Length; i++)
        {
            ifo[pgc + map + i] = (byte)(i + 1);
            var at = pgc + playback + i * 24;
            ifo[at] = cells[i].Kind;
            ifo[at + 5] = Digits(cells[i].Seconds / 60);
            ifo[at + 6] = Digits(cells[i].Seconds % 60);
            ifo[at + 7] = 0xC0;
            Put32(ifo, at + 8, cells[i].First);
            Put32(ifo, at + 20, cells[i].Last);
        }
        return ifo;
    }

    private static byte Digits(int value) => (byte)(value / 10 << 4 | value % 10);
    private static void Put16(byte[] data, int at, int value) => BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(at, 2), (ushort)value);
    private static void Put32(byte[] data, int at, int value) => BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(at, 4), (uint)value);
}
