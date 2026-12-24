using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Library;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.App.ViewModels;

public enum LibraryPageKind
{
    None,
    Home,
    Music,
    Videos,
    Playlists,
    Discs,
    Drive
}

/// <summary>A row of songs or videos.</summary>
public sealed class SongRow(LibraryItem item)
{
    public LibraryItem Item { get; } = item;
    public string Title => Item.Title;
    public string Artist => Item.Artist ?? "";
    public string Album => Item.Album ?? "";
    public string Year => Item.Year > 0 ? Item.Year.ToString() : "";
    public string Time => Item.Seconds > 0 ? MainViewModel.Clock(TimeSpan.FromSeconds(Item.Seconds)) : "";
}

/// <summary>A list that fills itself, as shown on the Playlists page.</summary>
public sealed record SmartRow(SmartList List, string Name);

/// <summary>An album or artist tile. Its cover is read from one of its files when first shown.</summary>
public sealed partial class GroupTile(LibraryGroup group, string name) : ObservableObject
{
    public LibraryGroup Group { get; } = group;
    public string Name { get; } = name;
    public string By => Group.By ?? "";
    public string Count => Words.F(Group.Items.Count == 1 ? "{0} song" : "{0} songs", Group.Items.Count);

    // The letter shown where there is no cover.
    public string Letter => Name.Length > 0 ? Name[..1].ToUpperInvariant() : "";

    [ObservableProperty] private Bitmap? _cover;
}

/// <summary>Home, the music and video library, and the person's playlists.</summary>
public sealed partial class LibraryViewModel : ObservableObject
{
    private readonly string? _file;
    private readonly MediaLibrary _library;
    private readonly Dictionary<string, Bitmap?> _covers = [];
    private CancellationTokenSource? _scanning;
    private CancellationTokenSource? _covering;
    private LibraryGroup? _opened;

    public PlaylistShelf Shelf { get; }

    public DiscViewModel Discs { get; }

    /// <param name="data">The app's folder. None: nothing is remembered, and playlists go to a temporary place.</param>
    public LibraryViewModel(string? data)
    {
        _file = data is null ? null : Path.Combine(data, "library.json");
        _library = _file is null ? new MediaLibrary() : MediaLibrary.Load(_file);
        Shelf = new PlaylistShelf(data is null
            ? Path.Combine(Path.GetTempPath(), "rmp-playlists-" + Guid.NewGuid().ToString("N"))
            : Path.Combine(data, "playlists"));
        foreach (var folder in _library.Folders) Folders.Add(folder);
        Discs = new DiscViewModel(data);
        Discs.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DiscViewModel.Heading) && IsDiscs) Heading = Discs.Heading;
        };
        Refresh();
    }

    public ObservableCollection<string> Folders { get; } = [];

    public bool HasFolders => Folders.Count > 0;

    public IReadOnlyList<LibraryItem> All => _library.Items;

    [ObservableProperty] private LibraryPageKind _page;
    [ObservableProperty] private int _tab; // songs, albums, artists
    [ObservableProperty] private int _sortIndex;
    [ObservableProperty] private int _genreIndex;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _scanningNow;
    [ObservableProperty] private string _heading = "";
    [ObservableProperty] private string _empty = "";
    [ObservableProperty] private IReadOnlyList<SongRow> _songs = [];
    [ObservableProperty] private IReadOnlyList<GroupTile> _tiles = [];
    [ObservableProperty] private IReadOnlyList<SavedPlaylist> _playlists = [];
    [ObservableProperty] private IReadOnlyList<SmartRow> _smart = [];
    [ObservableProperty] private IReadOnlyList<RecentEntry> _recent = [];
    [ObservableProperty] private IReadOnlyList<string> _sortChoices = Said("Title", "Artist", "Album", "Date added", "Year");
    [ObservableProperty] private IReadOnlyList<string> _genreChoices = [];
    [ObservableProperty] private IReadOnlyList<string> _tabChoices = Said("Songs", "Albums", "Artists");

    private static List<string> Said(params string[] english) => english.Select(Words.T).ToList();

    public bool IsHome => Page == LibraryPageKind.Home;
    public bool IsMusic => Page == LibraryPageKind.Music;
    public bool IsPlaylists => Page == LibraryPageKind.Playlists;
    public bool IsDiscs => Page == LibraryPageKind.Discs;
    /// <summary>A drive's page is about the drive, not about filling the library.</summary>
    public bool ShowAddFolder => Page != LibraryPageKind.Drive;
    // The disc page has its own buttons and nothing to search.
    public bool ShowTools => !IsDiscs;
    // On Home, what a search found; on Playlists, what is in a smart list.
    public bool ShowSongs => Songs.Count > 0 && (!IsPlaylists || InGroup);
    public bool ShowLists => IsPlaylists && !InGroup;
    public bool NoPlaylists => Playlists.Count == 0;
    public bool CanPlayListed => ShowSongs || ShowTiles;
    public bool ShowTiles => Tiles.Count > 0 && IsMusic;
    public bool ShowRecent => IsHome && Search.Length == 0 && Recent.Count > 0;
    public bool InGroup => _opened is not null;
    public bool ShowFilters => IsMusic && !InGroup && Tab == 0;

    partial void OnPageChanged(LibraryPageKind value)
    {
        _opened = null;
        Refresh();
    }

    partial void OnTabChanged(int value)
    {
        if (value < 0) return;
        _opened = null;
        Refresh();
    }

    partial void OnSortIndexChanged(int value)
    {
        if (value >= 0) Refresh();
    }

    partial void OnGenreIndexChanged(int value)
    {
        if (value >= 0) Refresh();
    }

    partial void OnSearchChanged(string value)
    {
        _opened = null;
        Refresh();
    }

    partial void OnRecentChanged(IReadOnlyList<RecentEntry> value) => OnPropertyChanged(nameof(ShowRecent));

    public void Open(GroupTile tile)
    {
        _opened = tile.Group;
        Refresh();
    }

    public void Open(SmartRow row)
    {
        _opened = new LibraryGroup(row.Name, null, SmartLists.Of(_library.Items, row.List));
        Refresh();
    }

    /// <summary>A file played to its end.</summary>
    public void CountPlay(string path)
    {
        if (_library.CountPlay(path)) Keep();
    }

    public void ForgetPlays()
    {
        if (_library.ForgetPlays()) Keep();
    }

    public void Back()
    {
        _opened = null;
        Refresh();
    }

    /// <summary>What "Play all" and "Shuffle and play" take: what is listed, or every song under the tiles.</summary>
    public List<LibraryItem> Listed() => Songs.Count > 0
        ? Songs.Select(r => r.Item).ToList()
        : Tiles.SelectMany(t => t.Group.Items).ToList();

    /// <summary>Makes the page's list again, from the library as it stands.</summary>
    public void Refresh()
    {
        _covering?.Cancel();
        var items = _library.Items;
        var genres = LibraryViews.Genres(LibraryViews.Songs(items));
        var chosen = GenreIndex > 0 && GenreIndex < GenreChoices.Count ? GenreChoices[GenreIndex] : null;
        List<string> choices = [Words.T("All genres"), .. genres];
        if (!choices.SequenceEqual(GenreChoices))
        {
            GenreChoices = choices;
            GenreIndex = chosen is null ? 0 : Math.Max(0, choices.IndexOf(chosen));
            return; // setting the index comes back here
        }

        IReadOnlyList<SongRow> songs = [];
        IReadOnlyList<GroupTile> tiles = [];
        var heading = "";
        var empty = "";

        switch (Page)
        {
            case LibraryPageKind.Home:
                heading = Words.T("Home");
                if (Search.Length > 0)
                {
                    songs = Rows(LibraryViews.Sorted(LibraryViews.Search(items, Search), SongOrder.Title));
                    if (songs.Count == 0) empty = Words.T("Nothing found.");
                }
                else if (!HasFolders) empty = Words.T("Add the folders that hold your music and videos to fill the library.");
                else if (Recent.Count == 0) empty = Words.T("What you play will show here.");
                break;

            case LibraryPageKind.Videos:
                heading = Words.T("Videos");
                songs = Rows(LibraryViews.Videos(LibraryViews.Search(items, Search)));
                if (songs.Count == 0) empty = EmptyWords("No videos in your folders yet.");
                break;

            case LibraryPageKind.Music:
                heading = Words.T("Music");
                if (_opened is not null)
                {
                    heading = _opened.Name ?? Words.T(Tab == 2 ? "Unknown artist" : "Unknown album");
                    songs = Rows(_opened.Items);
                    break;
                }
                var music = LibraryViews.Search(LibraryViews.Songs(items), Search);
                if (Tab == 0)
                {
                    var genre = GenreIndex > 0 && GenreIndex < GenreChoices.Count ? GenreChoices[GenreIndex] : null;
                    songs = Rows(LibraryViews.Sorted(LibraryViews.OfGenre(music, genre), (SongOrder)Math.Max(0, SortIndex)));
                }
                else
                {
                    var unknown = Words.T(Tab == 1 ? "Unknown album" : "Unknown artist");
                    var groups = Tab == 1 ? LibraryViews.Albums(music) : LibraryViews.Artists(music);
                    tiles = groups.Select(g => new GroupTile(g, g.Name ?? unknown)).ToList();
                }
                if (songs.Count == 0 && tiles.Count == 0) empty = EmptyWords("No music in your folders yet.");
                break;

            case LibraryPageKind.Playlists:
                heading = Words.T("Playlists");
                if (_opened is not null)
                {
                    heading = _opened.Name!;
                    songs = Rows(_opened.Items);
                    if (songs.Count == 0) empty = Words.T("Nothing in this list yet.");
                    break;
                }
                Smart = SmartLists.All(items).Select(l => new SmartRow(l, NameOf(l))).ToList();
                Playlists = Shelf.All()
                    .Where(p => p.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase)).ToList();
                break;

            case LibraryPageKind.Discs:
                heading = Discs.Heading;
                break;

            case LibraryPageKind.Drive:
                heading = Drive?.Name ?? "";
                songs = Rows(LibraryViews.Search(_driveFiles, Search));
                if (songs.Count == 0)
                    empty = Words.T(_readingDrive ? "Reading the drive…"
                        : Search.Length > 0 ? "Nothing found." : "No music or videos on this drive.");
                break;
        }

        Heading = heading;
        Empty = empty;
        Songs = songs;
        Tiles = tiles;
        foreach (var name in new[]
                 {
                     nameof(IsHome), nameof(IsMusic), nameof(IsPlaylists), nameof(ShowSongs), nameof(ShowTiles),
                     nameof(ShowRecent), nameof(CanPlayListed), nameof(InGroup), nameof(ShowFilters), nameof(ShowAddFolder),
                     nameof(ShowLists), nameof(NoPlaylists), nameof(IsDiscs), nameof(ShowTools)
                 })
            OnPropertyChanged(name);
        ReadCovers(tiles);
    }

    private static string NameOf(SmartList list) => list.Kind switch
    {
        SmartKind.RecentlyAdded => Words.T("Recently added"),
        SmartKind.MostPlayed => Words.T("Most played"),
        SmartKind.NeverPlayed => Words.T("Never played"),
        _ => Words.F("Genre: {0}", list.Genre)
    };

    private string EmptyWords(string nothing) =>
        Words.T(Search.Length > 0 ? "Nothing found." : HasFolders ? nothing : "Add the folders that hold your music and videos to fill the library.");

    private static List<SongRow> Rows(IEnumerable<LibraryItem> items) => items.Select(i => new SongRow(i)).ToList();

    // One cover at a time, away from the window's thread.
    private async void ReadCovers(IReadOnlyList<GroupTile> tiles)
    {
        var cancel = (_covering = new CancellationTokenSource()).Token;
        foreach (var tile in tiles)
        {
            var path = tile.Group.Items[0].Path;
            if (!_covers.TryGetValue(path, out var cover))
            {
                cover = await Task.Run(() => CoverArt.Decode(MediaTags.Read(path).Cover));
                if (cancel.IsCancellationRequested) return;
                _covers[path] = cover;
            }
            tile.Cover = cover;
        }
    }

    public async Task AddFolder(string folder)
    {
        if (!_library.AddFolder(folder)) return;
        Folders.Add(_library.Folders[^1]);
        OnPropertyChanged(nameof(HasFolders));
        Keep();
        await Scan();
    }

    public void RemoveFolder(string folder)
    {
        _scanning?.Cancel();
        _library.RemoveFolder(folder);
        Folders.Remove(folder);
        OnPropertyChanged(nameof(HasFolders));
        Keep();
        Refresh();
    }

    /// <summary>Reads the folders again. A second call starts over.</summary>
    public async Task Scan()
    {
        _scanning?.Cancel();
        var mine = _scanning = new CancellationTokenSource();
        var folders = _library.Folders.ToList();
        var before = _library.Items.ToList();
        if (folders.Count == 0) return;
        ScanningNow = true;
        Status = Words.T("Reading your folders…");
        try
        {
            var found = await Task.Run(() => LibraryScanner.Scan(folders, before, looked =>
            {
                if (looked % 50 == 0)
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (_scanning == mine && ScanningNow) Status = Words.F("Reading your folders… {0}", looked);
                    });
            }, mine.Token), mine.Token);
            if (_scanning != mine) return;
            _library.Adopt(found);
            Keep();
            var missing = _library.MissingFolders();
            Status = missing.Count == 0 ? "" : Words.F("Not there just now: {0}", string.Join(", ", missing));
            ScanningNow = false;
            Refresh();
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Close()
    {
        _scanning?.Cancel();
        _covering?.Cancel();
    }

    private void Keep()
    {
        if (_file is null) return;
        try
        {
            _library.Save(_file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = Words.F("Couldn't save the library: {0}", e.Message);
        }
    }

    /// <summary>Runs a change to the playlists, and says why if it can't be done.</summary>
    public bool Change(Action change)
    {
        try
        {
            change();
            Status = "";
            Refresh();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = Words.T("That couldn't be done. Check the name, and that the file can be written.");
            return false;
        }
    }

    public static List<QueueItem> Entries(IEnumerable<LibraryItem> items) =>
        items.Select(i => new QueueItem(i.Path, i.Title)).ToList();

    public void Retranslate()
    {
        var (sort, tab) = (SortIndex, Tab);
        SortChoices = Said("Title", "Artist", "Album", "Date added", "Year");
        TabChoices = Said("Songs", "Albums", "Artists");
        (SortIndex, Tab) = (sort, tab);
        Discs.Retranslate();
        Refresh();
    }
}
