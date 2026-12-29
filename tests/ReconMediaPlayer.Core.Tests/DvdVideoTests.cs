using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.TestMedia;
using Cell = ReconMediaPlayer.TestMedia.TestDvd.Cell;

namespace ReconMediaPlayer.Core.Tests;

public sealed class DvdVideoTests : IDisposable
{
    private const int Sector = DvdDisc.SectorSize;
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-dvd-").FullName;
    private readonly string _videos;

    public DvdVideoTests() => _videos = Directory.CreateDirectory(Path.Combine(_folder, "VIDEO_TS")).FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void TheLongestTitleIsTheMainOneWithItsChaptersAndSoundTracks()
    {
        TestDvd.Write(_videos,
            [new Cell(0, 1, 5)],
            [new Cell(0, 2, 60), new Cell(3, 3, 30), new Cell(4, 6, 120)]);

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
        TestDvd.Write(_videos, [new Cell(0, 1, 5)]);
        Assert.NotNull(DvdDisc.Read(_videos));

        Directory.Move(_videos, Path.Combine(_folder, "video_ts"));
        foreach (var file in Directory.GetFiles(Path.Combine(_folder, "video_ts")))
            File.Move(file, Path.Combine(Path.GetDirectoryName(file)!, Path.GetFileName(file).ToLowerInvariant()));
        Assert.NotNull(DvdDisc.Read(_folder));
    }

    [Fact]
    public void OnlyTheFirstCameraAngleIsPlayed()
    {
        // 0x50, 0x90 and 0xD0 are the first, a middle and the last part of an angle block.
        TestDvd.Write(_videos, [new Cell(0, 0, 10), new Cell(1, 1, 20, 0x50), new Cell(2, 2, 20, 0x90), new Cell(3, 3, 20, 0xD0), new Cell(4, 4, 10)]);

        var title = DvdDisc.Read(_folder)!.Main;

        Assert.Equal(TimeSpan.FromSeconds(40), title.Length);
        Assert.Equal([0L, 1L, 4L], title.Cells.Select(cell => cell.FirstSector));
    }

    [Fact]
    public void TimeFollowsEachPartsOwnLength()
    {
        // 100 sectors play for 60 seconds, then 300 for another 60.
        TestDvd.Write(_videos, [new Cell(0, 99, 60), new Cell(100, 399, 60)]);
        var title = DvdDisc.Read(_folder)!.Main;

        Assert.Equal(30, title.TimeAt(0.125).TotalSeconds, 0.01);
        Assert.Equal(90, title.TimeAt(0.625).TotalSeconds, 0.01);
        Assert.Equal(0.25, title.FractionAt(TimeSpan.FromSeconds(60)), 0.001);
        Assert.Equal(0.625, title.FractionAt(TimeSpan.FromSeconds(90)), 0.001);
        Assert.Equal(TimeSpan.FromSeconds(120), title.TimeAt(2));
        Assert.Equal(1, title.FractionAt(TimeSpan.FromHours(1)));
    }

    [Fact]
    public void TheDiscsTimeMapMakesTheClockExact()
    {
        TestDvd.Write(_videos, [new Cell(0, 99, 60)]);
        TestDvd.WriteTimeMap(_videos, 20, 50, 80);
        var title = DvdDisc.Read(_folder)!.Main;

        Assert.Equal(20, title.TimeAt(0.50).TotalSeconds, 0.01);
        Assert.Equal(40, title.TimeAt(0.80).TotalSeconds, 0.01);
        Assert.Equal(0.65, title.FractionAt(TimeSpan.FromSeconds(30)), 0.001);
    }

    [Fact]
    public void TheTitleReadsAsOneFileAcrossTheDiscsFilesAndCanBeSearched()
    {
        // The title takes sectors 0-1 and 4-6, leaving 2-3 out, over three files.
        TestDvd.Write(_videos, [new Cell(0, 1, 5), new Cell(4, 6, 5)]);
        Vob(1, 10, 11, 12);
        Vob(2, 13, 14, 15);
        Vob(3, 16);
        var disc = DvdDisc.Read(_folder)!;

        using var stream = new DvdTitleStream(disc, disc.Main);

        Assert.Equal(5 * Sector, stream.Length);
        var all = new MemoryStream();
        stream.CopyTo(all, 700);
        Assert.Equal(new byte[] { 10, 11, 14, 15, 16 }, Enumerable.Range(0, 5).Select(i => all.ToArray()[i * Sector]));

        stream.Position = 3 * Sector + 10;
        Assert.Equal(15, stream.ReadByte());
        stream.Seek(-1, SeekOrigin.End);
        Assert.Equal(16, stream.ReadByte());
        Assert.Equal(-1, stream.ReadByte());
        Assert.False(stream.CantPlay);
    }

    [Fact]
    public void TheDiscsOwnTableSaysWhichStreamEachLanguageIs()
    {
        TestDvd.Write(_videos, [new Cell(0, 1, 5)]);
        TestDvd.WriteSoundStreams(_videos, 1, 0);

        Assert.Equal(["fr", "en"], DvdDisc.Read(_folder)!.Main.Audio);
    }

    [Fact]
    public void SoundAndSubtitleStreamsAreNotedInTheOrderTheyAreMet()
    {
        // The second sound stream comes before the first, then a subtitle, then the first again.
        TestDvd.Write(_videos, [new Cell(0, 3, 5)]);
        File.WriteAllBytes(Path.Combine(_videos, "VTS_01_1.VOB"), [.. Carrying(0x81), .. Carrying(0x80), .. Carrying(0x20), .. Carrying(0x81)]);
        using var stream = new DvdTitleStream(_folder, 1);

        stream.CopyTo(Stream.Null);

        Assert.Equal([1, 0], stream.SoundStreams);
        Assert.Equal([0], stream.SubtitleStreams);

        static byte[] Carrying(byte kind)
        {
            // A pack header, then a private packet whose first byte says which stream it is.
            var sector = new byte[Sector];
            new byte[] { 0, 0, 1, 0xBA, 0x44 }.CopyTo(sector, 0);
            new byte[] { 0, 0, 1, 0xBD, 0x07, 0xEC, 0x80, 0x80, 0x05 }.CopyTo(sector, 14);
            sector[14 + 9 + 5] = kind;
            return sector;
        }
    }

    [Fact]
    public void AScrambledVideoIsNotPassedOnAndSaysItCantPlay()
    {
        TestDvd.Write(_videos, [new Cell(0, 1, 5)]);
        // A pack header, then a video packet whose flags say it is scrambled.
        var sector = new byte[Sector];
        new byte[] { 0, 0, 1, 0xBA, 0x44 }.CopyTo(sector, 0);
        new byte[] { 0, 0, 1, 0xE0, 0x07, 0xEC, 0x90 }.CopyTo(sector, 14);
        File.WriteAllBytes(Path.Combine(_videos, "VTS_01_1.VOB"), [.. sector, .. sector]);

        using var stream = new DvdTitleStream(_folder, 1);

        Assert.Equal(0, stream.Read(new byte[Sector * 2], 0, Sector * 2));
        Assert.True(stream.CantPlay);
    }

    [Fact]
    public void ADiscWithNoVideoFilesOrNoSuchTitleCantPlay()
    {
        TestDvd.Write(_videos, [new Cell(0, 1, 5)]);
        using var noFiles = new DvdTitleStream(_folder, 1);
        using var noTitle = new DvdTitleStream(_folder, 9);

        Assert.Equal(0, noFiles.Length);
        Assert.Equal(0, noTitle.Length);
        Assert.True(noFiles.CantPlay && noTitle.CantPlay);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ADamagedDiscIsNotReadAndNothingIsThrown(int damage)
    {
        TestDvd.Write(_videos, [new Cell(0, 1, 5)]);
        var index = Path.Combine(_videos, "VIDEO_TS.IFO");
        var title = Path.Combine(_videos, "VTS_01_0.IFO");
        if (damage == 0) File.WriteAllBytes(index, new byte[Sector * 2]);
        if (damage == 1) File.Delete(title);
        if (damage == 2) File.WriteAllBytes(title, File.ReadAllBytes(title)[..Sector]);
        if (damage == 3)
        {
            var bytes = File.ReadAllBytes(index);
            bytes[0xC5] = 0xFF;
            File.WriteAllBytes(index, bytes);
        }

        Assert.Null(DvdDisc.Read(_folder));
        Assert.Null(DvdDisc.Read(Path.Combine(_folder, "nothing")));
    }

    [Fact]
    public void AnAddressNamesAFolderOnThisComputerAndATitle()
    {
        var address = DvdAddress.Address(_folder, 2);

        Assert.True(DvdAddress.TryParse(address, out var root, out var title));
        Assert.Equal((_folder, 2), (root, title));
        // Number 0 is the disc from its start, with its menus.
        Assert.True(DvdAddress.TryParse(DvdAddress.Address(_folder, 0), out root, out title));
        Assert.Equal((_folder, 0), (root, title));
        foreach (var other in new[] { "dvd:#1", "dvd:film#1", @"dvd:\\server\share#1", "dvd://server/share#1", @"dvd:\\server\share#0",
                     $"dvd:{_folder}#100", $"dvd:{_folder}#-1", $"dvd:{_folder}", _folder })
            Assert.False(DvdAddress.Is(other), other);
    }

    private void Vob(int part, params byte[] marks) =>
        File.WriteAllBytes(Path.Combine(_videos, $"VTS_01_{part}.VOB"), marks.SelectMany(mark => Enumerable.Repeat(mark, Sector)).ToArray());
}
