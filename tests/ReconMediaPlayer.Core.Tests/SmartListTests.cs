using ReconMediaPlayer.Core.Library;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.Core.Tests;

public sealed class SmartListTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-smart-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private static LibraryItem Song(string name, int plays = 0, string? genre = null, int day = 1, bool video = false) => new()
    {
        Path = Path.Combine(Path.GetTempPath(), name), Folder = Path.GetTempPath(), Title = name, Plays = plays,
        Genre = genre, Added = new DateTime(2026, 1, day), IsVideo = video
    };

    [Fact]
    public void TheListsFillThemselves()
    {
        LibraryItem[] items = [Song("b", 2, "Rock", 1), Song("a", 0, "Jazz", 3), Song("c", 5, "rock", 2), Song("film", 9, video: true)];
        List<string> Titles(SmartKind kind, string? genre = null) =>
            SmartLists.Of(items, new SmartList(kind, genre)).Select(i => i.Title).ToList();

        Assert.Equal(["a", "c", "b"], Titles(SmartKind.RecentlyAdded));
        Assert.Equal(["c", "b"], Titles(SmartKind.MostPlayed));
        Assert.Equal(["a"], Titles(SmartKind.NeverPlayed));
        Assert.Equal(2, Titles(SmartKind.Genre, "Rock").Count);
        Assert.Equal(["Jazz", "Rock"], SmartLists.All(items).Skip(3).Select(l => l.Genre!), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void PlaysAreCountedKeptThroughAScanAndForgotten()
    {
        var library = new MediaLibrary { Items = [Song("a"), Song("b")] };
        Assert.True(library.CountPlay(Song("a").Path));
        Assert.False(library.CountPlay(Path.Combine(_folder, "not-known")));
        library.Adopt([Song("a"), Song("b"), Song("c")]);
        Assert.Equal([1, 0, 0], library.Items.Select(i => i.Plays));
        Assert.True(library.ForgetPlays());
        Assert.False(library.ForgetPlays());
        Assert.All(library.Items, i => Assert.Equal(0, i.Plays));
    }

    [Theory]
    [InlineData("list.pls")]
    [InlineData("list.xspf")]
    [InlineData("list.wpl")]
    public void AListComesBackAsItWasSaved(string name)
    {
        var near = Path.Combine(_folder, "music", "One & two #1 100%.mp3");
        var far = Path.Combine(Path.GetTempPath(), "Ünder.mp3");
        var path = Path.Combine(_folder, name);
        M3u.Write(path, [new QueueItem(near, "One <&> two"), new QueueItem(far), new QueueItem("https://example.org/a.mp3")]);

        var read = M3u.Read(path).Items;

        Assert.Equal([near, far, "https://example.org/a.mp3"], read.Select(i => i.Path));
        Assert.Equal(QueueProblem.WebAddress, read[2].Problem);
        if (name != "list.wpl") Assert.Equal("One <&> two", read[0].Title); // WPL has no place for titles
        // And on into an ordinary list, losing nothing.
        var again = Path.Combine(_folder, "again.m3u8");
        M3u.Write(again, read);
        Assert.Equal(read.Select(i => i.Path), M3u.Read(again).Items.Select(i => i.Path));
    }

    [Fact]
    public void ListsMadeElsewhereAreRead()
    {
        var pls = Path.Combine(_folder, "other.pls");
        File.WriteAllText(pls, "[playlist]\nFile2=two.mp3\nFile1=one.mp3\nTitle1=First\nNumberOfEntries=2\n");
        Assert.Equal(["First", "two"], M3u.Read(pls).Items.Select(i => i.Title));

        var xspf = Path.Combine(_folder, "other.xspf");
        File.WriteAllText(xspf,
            "<?xml version=\"1.0\"?><playlist version=\"1\" xmlns=\"http://xspf.org/ns/0/\"><trackList>" +
            "<track><location>my%20song.mp3</location></track></trackList></playlist>");
        Assert.Equal(Path.Combine(_folder, "my song.mp3"), M3u.Read(xspf).Items.Single().Path);

        var wpl = Path.Combine(_folder, "other.wpl");
        File.WriteAllText(wpl, "<?wpl version=\"1.0\"?><smil><body><seq><media src=\"sub\\x.mp3\"/></seq></body></smil>");
        Assert.Equal(Path.Combine(_folder, "sub", "x.mp3"), M3u.Read(wpl).Items.Single().Path);
    }

    [Theory]
    [InlineData("bad.xspf", "<not xml")]
    [InlineData("bad.wpl", "")]
    public void ABrokenListIsUnreadableNotFatal(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, text);
        Assert.Equal([path], QueueSources.Load([path]).Unreadable);
    }

    [Fact]
    public void OnlyAnM3uListBecomesTheQueuesOwnFile()
    {
        var pls = Path.Combine(_folder, "a.pls");
        M3u.Write(pls, [new QueueItem(Path.Combine(_folder, "a.mp3"))]);
        var source = QueueSources.Load([pls]);
        Assert.True(source.OneList);
        Assert.Null(source.Playlist);
        Assert.Null(source.Style);
    }

    [Fact]
    public void AListOnAnotherComputerIsAskedAbout()
    {
        var path = Path.Combine(_folder, "far.xspf");
        File.WriteAllText(path,
            "<playlist version=\"1\" xmlns=\"http://xspf.org/ns/0/\"><trackList>" +
            "<track><location>file://somewhere/share/a.mp3</location></track></trackList></playlist>");
        var item = M3u.Read(path).Items.Single();
        Assert.Equal(QueueProblem.OtherComputer, item.Problem);
        Assert.Equal("somewhere", item.Computer);
    }
}
