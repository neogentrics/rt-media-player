using ReconMediaPlayer.Core.Library;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.Core.Tests;

public sealed class AudiobookTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-book-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string In(string name) => Path.Combine(_folder, name);

    private string Sound(string name)
    {
        var path = In(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!File.Exists(path)) MediaFactory.WriteWav(path, seconds: 1);
        return path;
    }

    private string Sheet(string name, string text)
    {
        File.WriteAllText(In(name), text);
        return In(name);
    }

    [Fact]
    public void ASheetForOneFileNamesItsTracks()
    {
        Sound("album.wav");
        var sheet = Sheet("album.cue", """
            REM a made-up album
            PERFORMER "The Testers"
            TITLE "Three Parts"
            FILE "album.wav" WAVE
              TRACK 01 AUDIO
                TITLE "Opening"
                INDEX 01 00:00:00
              TRACK 02 AUDIO
                TITLE "Middle"
                PERFORMER "A Guest"
                INDEX 00 01:00:00
                INDEX 01 01:02:37
              TRACK 03 AUDIO
                INDEX 01 05:00:00
            """);

        var album = CueSheet.Read(sheet)!;

        Assert.Equal("Three Parts", album.Title);
        Assert.Equal(["Opening", "Middle", null], album.Tracks.Select(t => t.Title));
        Assert.Equal("A Guest", album.Tracks[1].Performer);
        Assert.Equal(TimeSpan.FromSeconds(62 + 37 / 75.0), album.Tracks[1].Start);
        Assert.Equal(sheet, CueSheet.Beside(In("album.wav")));

        var opened = QueueSources.Load([sheet]);
        var item = Assert.Single(opened.Items);
        Assert.Equal((In("album.wav"), "Three Parts", sheet), (item.Path, item.Title, item.Cue));
        Assert.Null(opened.Playlist); // never written over
    }

    [Fact]
    public void ASheetWithAFileToATrackIsAList()
    {
        Sound("one.wav");
        Sound("two.wav");
        // Made from .wav files of which this one is now kept under another ending.
        var sheet = Sheet("two-files.cue", "FILE \"one.wav\" WAVE\r\n TRACK 01 AUDIO\r\n  TITLE \"First\"\r\n  INDEX 01 00:00:00\r\n"
            + "FILE \"two.flac\" WAVE\r\n TRACK 02 AUDIO\r\n  TITLE \"Second\"\r\n  INDEX 01 00:00:00\r\n");

        var opened = QueueSources.Load([sheet]);

        Assert.Equal([In("one.wav"), In("two.wav")], opened.Items.Select(i => i.Path));
        Assert.Equal(["First", "Second"], opened.Items.Select(i => i.Title));
    }

    [Theory]
    [InlineData("https://example.com/a.wav")]
    [InlineData(@"\\somewhere\share\a.wav")]
    [InlineData("//somewhere/share/a.wav")]
    [InlineData("notes.txt")]
    [InlineData("gone.wav")]
    public void ASheetReachesOnlyForSoundFilesOnThisComputer(string named)
    {
        File.WriteAllText(In("notes.txt"), "not sound");
        var sheet = Sheet("bad.cue", $"FILE \"{named}\" WAVE\n TRACK 01 AUDIO\n  INDEX 01 00:00:00\n");

        Assert.Null(CueSheet.Read(sheet));
        var opened = QueueSources.Load([sheet]);
        Assert.Empty(opened.Items);
        Assert.Equal([sheet], opened.Unreadable);
    }

    [Fact]
    public void FilesAreCountedAsPeopleCount()
    {
        string[] names = ["Chapter 10", "chapter 2", "Chapter 1", "Appendix", "Chapter 02b"];
        Assert.Equal(["Appendix", "Chapter 1", "chapter 2", "Chapter 02b", "Chapter 10"], names.Order(NaturalOrder.Instance));
    }

    [Fact]
    public void PlacesAndBookmarksAreKept()
    {
        var data = In("data");
        var books = new Books(data);
        var hour = TimeSpan.FromHours(1);
        books.Leave("/b/long.mp3", TimeSpan.FromSeconds(90.5), hour);
        books.Mark("/b/long.mp3", TimeSpan.FromMinutes(20), "Later");
        var first = books.Mark("/b/long.mp3", TimeSpan.FromMinutes(5), "Early");
        books.Rename(first, "The key");
        books.LeaveFolder("/b", "/b/long.mp3");
        books.Save();

        var again = new Books(data);
        Assert.Equal(TimeSpan.FromSeconds(90.5), again.Place("/b/long.mp3"));
        Assert.Equal(["The key", "Later"], again.Bookmarks("/b/long.mp3").Select(b => b.Name));
        Assert.Equal("/b/long.mp3", again.Folder("/b")!.File);

        // Just started again: what was kept stands. Finished: nothing to carry on from.
        again.Leave("/b/long.mp3", TimeSpan.FromSeconds(1), hour);
        Assert.Equal(TimeSpan.FromSeconds(90.5), again.Place("/b/long.mp3"));
        again.Leave("/b/long.mp3", hour, hour);
        Assert.Equal(TimeSpan.Zero, again.Place("/b/long.mp3"));

        again.Leave("/b/long.mp3", TimeSpan.FromMinutes(1), hour);
        again.ForgetPlaces();
        var after = new Books(data);
        Assert.Equal(TimeSpan.Zero, after.Place("/b/long.mp3"));
        Assert.Null(after.Folder("/b"));
        Assert.Equal(2, after.Bookmarks("/b/long.mp3").Count);
        after.Unmark("/b/long.mp3", after.Bookmarks("/b/long.mp3")[0]);
        Assert.Single(new Books(data).Bookmarks("/b/long.mp3"));
    }

    [Fact]
    public void ADamagedFileIsSetAside()
    {
        File.WriteAllText(In("books.json"), "{ not json");
        var books = new Books(_folder);
        Assert.Empty(books.Bookmarks("x"));
        Assert.Equal("{ not json", File.ReadAllText(In("books.json.damaged")));
    }

    [Fact]
    public void NumberedFilesOfAFolderAreTheParts()
    {
        var items = new[] { "Story/part 10.mp3", "Story/part 2.mp3", "Story/cover song.mp3", "Other/part 1.mp3" }
            .Select(n => new QueueItem(Sound(n))).ToList();

        var parts = Books.Parts(items, items[0]);

        Assert.Equal([items[1], items[0]], parts);
        Assert.Empty(Books.Parts(items, items[2])); // no number
        Assert.Empty(Books.Parts(items, items[3])); // alone

        Assert.False(Books.LooksLikeBook(parts)); // short and saying nothing: an album
        parts[0].Details = new TrackDetails(null, null, null, TimeSpan.FromMinutes(20));
        Assert.True(Books.LooksLikeBook(parts));
        parts[0].Details = new TrackDetails(null, null, null, TimeSpan.Zero) { Genre = "Audiobook" };
        Assert.True(Books.LooksLikeBook(parts));
    }

    [Fact]
    public void TheSleepTimerFadesAndStops()
    {
        var timer = new SleepTimer();
        var now = new DateTime(2026, 12, 23, 22, 0, 0, DateTimeKind.Utc);
        Assert.Equal((1.0, false), timer.Tick(now, null));

        timer.Set(SleepChoice.Minutes15, now);
        Assert.Equal((1.0, false), timer.Tick(now.AddMinutes(14), null));
        var fading = timer.Tick(now.AddMinutes(15).AddSeconds(-5), null);
        Assert.Equal(0.5, fading.Level, 2);
        Assert.False(fading.Stop);
        Assert.Equal((0.0, true), timer.Tick(now.AddMinutes(15), null));

        timer.Set(SleepChoice.EndOfChapter, now);
        Assert.Equal((1.0, false), timer.Tick(now, null)); // the end isn't known yet
        Assert.Equal((1.0, false), timer.Tick(now, TimeSpan.FromMinutes(3)));
        Assert.True(timer.Tick(now, TimeSpan.FromMilliseconds(100)).Stop);
    }

    [Fact]
    public void TheChapterAtATime()
    {
        Chapter[] chapters = [new("a", TimeSpan.FromSeconds(1)), new("b", TimeSpan.FromSeconds(10))];
        Assert.Equal(-1, Chapters.At(chapters, TimeSpan.Zero));
        Assert.Equal(0, Chapters.At(chapters, TimeSpan.FromSeconds(5)));
        Assert.Equal(1, Chapters.At(chapters, TimeSpan.FromSeconds(10)));
    }
}
