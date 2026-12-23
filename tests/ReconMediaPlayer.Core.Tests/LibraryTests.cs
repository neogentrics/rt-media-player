using ReconMediaPlayer.Core.Library;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.Core.Tests;

public sealed class LibraryTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-lib-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Song(string name, string? artist = null, string? album = null, string? genre = null, uint track = 0)
    {
        var path = Path.Combine(_folder, "music", name + ".wav");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        MediaFactory.WriteWav(path, seconds: 1);
        using var file = TagLib.File.Create(path);
        file.Tag.Title = name;
        if (artist is not null) file.Tag.Performers = [artist];
        if (album is not null) file.Tag.Album = album;
        if (genre is not null) file.Tag.Genres = [genre];
        file.Tag.Track = track;
        file.Save();
        return path;
    }

    private List<LibraryItem> Scan(List<LibraryItem>? before = null) =>
        LibraryScanner.Scan([Path.Combine(_folder, "music")], before ?? []);

    [Fact]
    public void AScanReadsWhatTheFilesSayAndLeavesThemAlone()
    {
        var path = Song("First", "Ada", "Blue", "Folk", 2);
        MediaFactory.WriteAvi(Path.Combine(_folder, "music", "clip.avi"), seconds: 1);
        File.WriteAllText(Path.Combine(_folder, "music", "notes.txt"), "not media");
        var bytes = File.ReadAllBytes(path);

        var items = Scan();

        Assert.Equal(2, items.Count);
        var song = items.Single(i => !i.IsVideo);
        Assert.Equal(("First", "Ada", "Blue", "Folk", 2), (song.Title, song.Artist, song.Album, song.Genre, song.Track));
        Assert.Equal("clip", LibraryViews.Videos(items).Single().Title);
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void ANewScanKeepsWhatHasNotChangedAndDropsWhatIsGone()
    {
        var one = Song("one");
        var two = Song("two");
        var first = Scan();
        File.Delete(two);

        var again = Scan(first);

        Assert.Same(first.Single(i => i.Path == one).Title, again.Single().Title); // not read again
    }

    [Fact]
    public void AFolderThatIsNotThereKeepsWhatItHad()
    {
        Song("one");
        var library = new MediaLibrary();
        library.AddFolder(Path.Combine(_folder, "music"));
        library.Items = Scan();
        Directory.Move(Path.Combine(_folder, "music"), Path.Combine(_folder, "unplugged"));

        library.Items = LibraryScanner.Scan(library.Folders, library.Items);

        Assert.Single(library.Items);
        Assert.Single(library.MissingFolders());
    }

    [Fact]
    public void RemovingAFolderForgetsItAndKeepsTheFiles()
    {
        var path = Song("one");
        var library = new MediaLibrary();
        Assert.True(library.AddFolder(Path.Combine(_folder, "music")));
        Assert.False(library.AddFolder(Path.Combine(_folder, "music") + Path.DirectorySeparatorChar));
        library.Items = Scan();

        var file = Path.Combine(_folder, "data", "library.json");
        library.Save(file);
        var read = MediaLibrary.Load(file);
        Assert.Equal(library.Items.Single(), read.Items.Single());

        read.RemoveFolder(read.Folders.Single());
        Assert.Empty(read.Items);
        Assert.True(File.Exists(path));
        File.WriteAllText(file, "{ broken");
        Assert.Empty(MediaLibrary.Load(file).Folders);
    }

    private static LibraryItem Item(string title, string? artist = null, string? album = null, string? genre = null,
        int track = 0, string? albumArtist = null) => new()
    {
        Path = "/music/" + title + ".mp3", Folder = "/music", Title = title, Artist = artist, Album = album,
        Genre = genre, Track = track, AlbumArtist = albumArtist
    };

    [Fact]
    public void AlbumsAndArtistsAreGroupedByWhoseTheyAre()
    {
        LibraryItem[] items =
        [
            Item("b", "Ada", "Hits", track: 2), Item("a", "Ada", "Hits", track: 1),
            Item("c", "Ben", "Hits"), Item("d", "Cy", "Mixed", albumArtist: "Various"),
            Item("e", "Di", "Mixed", albumArtist: "Various"), Item("f")
        ];

        var albums = LibraryViews.Albums(items);
        Assert.Equal(["Hits/Ada", "Hits/Ben", "Mixed/Various", "/"], albums.Select(a => $"{a.Name}/{a.By}"));
        Assert.Equal(["a", "b"], albums[0].Items.Select(i => i.Title));
        Assert.Equal(["Ada", "Ben", "Various", null], LibraryViews.Artists(items).Select(a => a.Name));
    }

    [Fact]
    public void SearchNeedsEveryWordAndForgivesCapitalsAndAccents()
    {
        LibraryItem[] items = [Item("Café Morning", "Zoë"), Item("Evening", "Zoe", genre: "Jazz"), Item("Morning", "Max")];

        Assert.Equal(["Café Morning"], LibraryViews.Search(items, "cafe zoe").Select(i => i.Title));
        Assert.Equal(["Evening"], LibraryViews.Search(items, "jazz").Select(i => i.Title));
        Assert.Equal(3, LibraryViews.Search(items, "  ").Count());
        Assert.Equal(["Jazz"], LibraryViews.Genres(items));
    }

    [Fact]
    public void TwoThousandEntriesAreSearchedAtOnce()
    {
        var items = Enumerable.Range(0, 2000).Select(i => Item($"track {i}", $"artist {i % 50}", $"album {i % 200}")).ToList();
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.Single(LibraryViews.Search(items, "1999"));
        Assert.Equal(200, LibraryViews.Albums(items).Count);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"{watch.Elapsed}");
    }
}
