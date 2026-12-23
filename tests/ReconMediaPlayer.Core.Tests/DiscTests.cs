using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.Core.Tests;

// All the disc tests are in one class: they share the variable that names the disc image.
public sealed class DiscTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-disc-").FullName;
    private readonly string? _before = Environment.GetEnvironmentVariable("RMP_DISC_IMAGE");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("RMP_DISC_IMAGE", _before);
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void ADataPartAndTheGapBeforeItAreNotSound()
    {
        var toc = new DiscToc([new(1, 0, false), new(2, 15000, false), new(3, 41400, true)], 60000);

        var sound = toc.Sound();

        Assert.Equal([1, 2], sound.Select(t => t.Number));
        Assert.Equal(200, sound[0].Length.TotalSeconds);
        Assert.Equal(200, sound[1].Length.TotalSeconds); // 26400 sectors less the gap of 11400
    }

    [Fact]
    public void ADiscOfFilesOnlyIsNotAnAudioCd() =>
        Assert.Empty(new DiscToc([new(1, 0, true)], 1000).Sound());

    [Fact]
    public void WindowsTableIsRead()
    {
        var table = new byte[804];
        (table[2], table[3]) = (1, 2);
        Entry(0, 1, 0, 0, 2, 0);       // starts at two seconds: sector 0
        Entry(1, 2, 0x04, 3, 2, 0);    // a data track at 3:02
        Entry(2, 0xAA, 0, 4, 2, 5);    // the end

        var toc = DiscToc.FromWindows(table)!;

        Assert.Equal([new TocTrack(1, 0, false), new TocTrack(2, 13500, true)], toc.Tracks);
        Assert.Equal(18005, toc.End);
        Assert.Null(DiscToc.FromWindows(new byte[804]));

        void Entry(int at, int number, int control, int minutes, int seconds, int sectors)
        {
            var from = 4 + at * 8;
            table[from + 1] = (byte)(0x10 | control);
            table[from + 2] = (byte)number;
            (table[from + 5], table[from + 6], table[from + 7]) = ((byte)minutes, (byte)seconds, (byte)sectors);
        }
    }

    [Theory]
    [InlineData("cdda:D:#3", true)]
    [InlineData("cdda:/dev/sr0#12", true)]
    [InlineData("cdda:D:#0", false)]
    [InlineData("cdda:D:#100", false)]
    [InlineData("cdda:/etc/passwd#1", false)]
    [InlineData("cdda://example.com/x#1", false)]
    [InlineData("cdda:D:\\music.cue#1", false)]
    [InlineData("D:\\music\\#1", false)]
    public void OnlyADriveAndATrackNumberAreADiscTrack(string path, bool expected) => Assert.Equal(expected, AudioCd.Is(path));

    [Fact]
    public void APlaylistKeepsADiscTrack()
    {
        var list = Path.Combine(_folder, "mix.m3u8");
        var queue = new PlayQueue();
        queue.Add([new QueueItem("cdda:D:#2", "Second")]);
        M3u.Write(list, queue.Items);

        var item = Assert.Single(M3u.Read(list).Items);

        Assert.Equal("cdda:D:#2", item.Path);
        Assert.Equal(QueueProblem.None, item.Problem);
    }

    [Fact]
    public void DiscsSeenAreKeptNewestFirst()
    {
        var shelf = new DiscShelf(_folder);
        shelf.Keep(new SeenDisc { Id = "a", Title = "One" });
        shelf.Keep(new SeenDisc { Id = "b", Title = "Two" });
        shelf.Keep(new SeenDisc { Id = "a", Title = "One again" });

        Assert.Equal(["One again", "Two"], new DiscShelf(_folder).All.Select(d => d.Title!));

        File.WriteAllText(Path.Combine(_folder, "discs.json"), "not json");
        Assert.Empty(new DiscShelf(_folder).All);
    }

    [Fact]
    public void AMacsDiscIsItsFilesInNumberOrder()
    {
        var volume = Directory.CreateDirectory(Path.Combine(_folder, "Audio CD")).FullName;
        File.WriteAllText(Path.Combine(volume, ".TOC.plist"), "");
        foreach (var name in new[] { "10 Audio Track.aiff", "2 Audio Track.aiff", "1 Audio Track.aiff" })
            File.WriteAllBytes(Path.Combine(volume, name), new byte[4096 + 176400]);
        Directory.CreateDirectory(Path.Combine(_folder, "Macintosh HD"));
        var drives = new MacDiscDrives(_folder);

        Assert.Equal([volume], drives.Drives());
        var disc = drives.Read(volume)!;

        Assert.Equal(["1 Audio Track.aiff", "2 Audio Track.aiff", "10 Audio Track.aiff"], disc.Songs.Select(s => Path.GetFileName(s.Location)));
        Assert.Equal(1, disc.Songs[0].Length.TotalSeconds);
    }

    [Fact]
    public async Task TheEnginePlaysATrackFromADisc()
    {
        // A Mac plays the files its system makes of a disc, so the engine's disc reader isn't used there.
        if (OperatingSystem.IsMacOS()) return;
        var image = TestDisc.Make(_folder, 2, 3, 2);
        Environment.SetEnvironmentVariable("RMP_DISC_IMAGE", image);
        var disc = new ImageDiscDrives(image).Read(image)!;
        using var engine = new PlayerEngine("--aout=dummy");

        engine.Open(disc.Songs[1].Location);

        await Until(() => engine.State == PlayerState.Playing && engine.Duration > TimeSpan.Zero);
        Assert.InRange(engine.Duration.TotalSeconds, 2.5, 3.5);
        await Until(() => engine.State == PlayerState.Ended);
        Assert.True(engine.HasLength);

        engine.Open(disc.Songs[0].Location);
        await Until(() => engine.State == PlayerState.Playing);
        engine.Stop();
        Assert.Equal(PlayerState.Stopped, engine.State);

        // An image carries no names, so none are made up.
        var names = await DiscText.Read(image, TimeSpan.FromSeconds(20));
        Assert.Equal(3, names.Count);
        Assert.All(names, n => Assert.Null(n.Title));
    }

    private static async Task Until(Func<bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!done())
        {
            Assert.True(DateTime.UtcNow < deadline, "It didn't happen in time.");
            await Task.Delay(25);
        }
    }
}
