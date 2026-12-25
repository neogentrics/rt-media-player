using System.Buffers.Binary;
using ReconMediaPlayer.Core.Discs;

namespace ReconMediaPlayer.Core.Tests;

/// <summary>Home-made DVD indexes, built byte by byte. No real disc's data is used.</summary>
public sealed class DvdVideoTests : IDisposable
{
    private const int Sector = DvdDisc.SectorSize;
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-dvd-").FullName;
    private readonly string _videos;

    public DvdVideoTests() => _videos = Directory.CreateDirectory(Path.Combine(_folder, "VIDEO_TS")).FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed record Cell(int First, int Last, byte Minutes, byte Seconds, byte Kind = 0);

    [Fact]
    public void TheLongestTitleIsTheMainOneWithItsChaptersAndSoundTracks()
    {
        WriteDisc(
            [new Cell(0, 1, 0, 0x05)],
            [new Cell(0, 2, 0x01, 0x00), new Cell(3, 3, 0, 0x30), new Cell(4, 6, 0x02, 0x00)]);

        var disc = DvdDisc.Read(_folder)!;

        Assert.Equal(2, disc.Titles.Count);
        Assert.Equal(2, disc.Main.Number);
        Assert.Equal(TimeSpan.FromSeconds(210), disc.Main.Length);
        Assert.Equal([TimeSpan.Zero, TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(90)], disc.Main.Chapters);
        Assert.Equal(["en", "fr"], disc.Main.Audio);
        Assert.Equal(["es"], disc.Main.Subtitles);
    }

    [Fact]
    public void TheDriveTheVideoFolderAndALowerCaseFolderAllRead()
    {
        WriteDisc([new Cell(0, 1, 0, 0x05)]);
        Assert.NotNull(DvdDisc.Read(_videos));

        Directory.Move(_videos, Path.Combine(_folder, "video_ts"));
        foreach (var file in Directory.GetFiles(Path.Combine(_folder, "video_ts")))
            File.Move(file, Path.Combine(Path.GetDirectoryName(file)!, Path.GetFileName(file).ToLowerInvariant()));
        Assert.NotNull(DvdDisc.Read(_folder));
    }

    [Fact]
    public void OnlyTheFirstCameraAngleIsPlayed()
    {
        // 0x50, 0x90 and 0xD0 are the first, a middle and the last cell of an angle block.
        WriteDisc([new Cell(0, 0, 0, 0x10), new Cell(1, 1, 0, 0x20, 0x50), new Cell(2, 2, 0, 0x20, 0x90), new Cell(3, 3, 0, 0x20, 0xD0), new Cell(4, 4, 0, 0x10)]);

        var title = DvdDisc.Read(_folder)!.Main;

        Assert.Equal(TimeSpan.FromSeconds(40), title.Length);
        Assert.Equal([0L, 1L, 4L], title.Cells.Select(cell => cell.FirstSector));
    }

    [Fact]
    public void TheTitleReadsAsOneFileAcrossTheDiscsFilesAndCanBeSearched()
    {
        // The title takes sectors 0-1 and 4-6, leaving 2-3 out, over three files.
        WriteDisc([new Cell(0, 1, 0, 0x05), new Cell(4, 6, 0, 0x05)]);
        Vob(1, 0, 1, 2);
        Vob(2, 3, 4, 5);
        Vob(3, 6);
        var disc = DvdDisc.Read(_folder)!;

        using var stream = new DvdTitleStream(disc, disc.Main);

        Assert.Equal(5 * Sector, stream.Length);
        var all = new MemoryStream();
        stream.CopyTo(all, 700);
        Assert.Equal(new byte[] { 0, 1, 4, 5, 6 }, Enumerable.Range(0, 5).Select(i => all.ToArray()[i * Sector]));

        stream.Position = 3 * Sector + 10;
        Assert.Equal(5, stream.ReadByte());
        stream.Seek(-1, SeekOrigin.End);
        Assert.Equal(6, stream.ReadByte());
        Assert.Equal(-1, stream.ReadByte());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ADamagedDiscIsNotReadAndNothingIsThrown(int damage)
    {
        WriteDisc([new Cell(0, 1, 0, 0x05)]);
        var index = Path.Combine(_videos, "VIDEO_TS.IFO");
        var title = Path.Combine(_videos, "VTS_01_0.IFO");
        if (damage == 0) File.WriteAllBytes(index, new byte[Sector * 2]);
        if (damage == 1) File.Delete(title);
        if (damage == 2) File.WriteAllBytes(title, File.ReadAllBytes(title)[..Sector]);
        if (damage == 3)
        {
            var bytes = File.ReadAllBytes(index);
            Put32(bytes, 0xC4, 0x00FFFFFF);
            File.WriteAllBytes(index, bytes);
        }

        Assert.Null(DvdDisc.Read(_folder));
        Assert.Null(DvdDisc.Read(Path.Combine(_folder, "nothing")));
    }

    private void Vob(int part, params byte[] marks) =>
        File.WriteAllBytes(Path.Combine(_videos, $"VTS_01_{part}.VOB"), marks.SelectMany(mark => Enumerable.Repeat(mark, Sector)).ToArray());

    /// <summary>One title set for each list of cells, each with one title of one chapter per cell.</summary>
    private void WriteDisc(params Cell[][] titles)
    {
        var index = new byte[Sector * 2];
        "DVDVIDEO-VMG"u8.CopyTo(index);
        Put32(index, 0xC4, 1);
        Put16(index, Sector, titles.Length);
        for (var t = 0; t < titles.Length; t++)
        {
            var entry = Sector + 8 + t * 12;
            index[entry + 6] = (byte)(t + 1);
            index[entry + 7] = 1;
            WriteTitleSet(t + 1, titles[t]);
        }
        File.WriteAllBytes(Path.Combine(_videos, "VIDEO_TS.IFO"), index);
    }

    private void WriteTitleSet(int number, Cell[] cells)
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
            ifo[at + 5] = cells[i].Minutes;
            ifo[at + 6] = cells[i].Seconds;
            ifo[at + 7] = 0xC0;
            Put32(ifo, at + 8, cells[i].First);
            Put32(ifo, at + 20, cells[i].Last);
        }
        File.WriteAllBytes(Path.Combine(_videos, $"VTS_{number:00}_0.IFO"), ifo);
    }

    private static void Put16(byte[] data, int at, int value) => BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(at, 2), (ushort)value);
    private static void Put32(byte[] data, int at, int value) => BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(at, 4), (uint)value);
}
