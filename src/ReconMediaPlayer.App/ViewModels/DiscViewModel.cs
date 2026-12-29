using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.App.ViewModels;

/// <summary>A track on the CD page. A track of a disc that isn't in the drive can't be played.</summary>
public sealed record DiscRow(int Number, string Title, string Artist, string Time);

/// <summary>A media file that is on the disc beside its tracks.</summary>
public sealed record DiscFileRow(string Name, string Path);

/// <summary>A video on the DVD in the drive.</summary>
public sealed record DvdRow(int Number, string Name, string Time);

/// <summary>A disc seen before.</summary>
public sealed record SeenRow(SeenDisc Disc, string Title, string Detail);

/// <summary>A drive's entry in the sidebar.</summary>
public sealed record DriveEntry(string Drive, DriveKind Kind, string Name);

/// <summary>The disc in the drive, and the discs seen lately. Drives are never asked on the window's thread.</summary>
public sealed partial class DiscViewModel : ObservableObject
{
    private static readonly TimeSpan NameWait = TimeSpan.FromSeconds(20);
    private IReadOnlyList<DiscName> _names = [];
    private string? _at = "";
    private Task _check = Task.CompletedTask;
    private bool _looked;
    private IReadOnlyList<(string Drive, DriveKind Kind, string? Mark)> _units = [];
    // A disc that is in but isn't an Audio CD: its drive, and what could be read of it.
    private (string Drive, DiscContents? Contents)? _other;
    // The videos of the DVD in a drive, where they could be read.
    private (string Drive, DvdDisc Disc)? _dvd;
    private bool _dvdHasMenus;
    // Discs and USB sticks are full of clips a few seconds long; they aren't listed.
    private static readonly TimeSpan ShortestListed = TimeSpan.FromSeconds(10);
    // The name of the disc last read in each drive, while that disc is still in it.
    private readonly Dictionary<string, (string Mark, string Name)> _named = [];

    public DiscViewModel(string? data)
    {
        Shelf = new DiscShelf(data);
        ListSeen();
        Show();
    }

    public IDiscDrives Drives { get; set; } = DiscDrives.ForThisComputer();

    /// <summary>Reads the names a disc carries. Tests answer for themselves.</summary>
    public Func<string, TimeSpan, Task<IReadOnlyList<DiscName>>> ReadNames { get; set; } = DiscText.Read;

    public DiscShelf Shelf { get; }

    /// <summary>Whether discs seen are kept: the person's choice about what is remembered.</summary>
    public bool Remember { get; set; } = true;

    /// <summary>The Audio CD in a drive, or null.</summary>
    public Disc? Disc { get; private set; }

    /// <summary>A disc was put in, taken out, or its names arrived.</summary>
    public event Action? Changed;

    public event Action<Disc>? Inserted;

    public event Action? DvdInserted;

    [ObservableProperty] private IReadOnlyList<DiscRow> _rows = [];
    [ObservableProperty] private IReadOnlyList<DiscFileRow> _files = [];
    [ObservableProperty] private IReadOnlyList<DvdRow> _videos = [];
    [ObservableProperty] private IReadOnlyList<SeenRow> _seen = [];
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _hasDrive;
    [ObservableProperty] private SeenDisc? _looking; // a disc seen before, being looked at

    /// <summary>One for each drive the computer has.</summary>
    [ObservableProperty] private IReadOnlyList<DriveEntry> _driveEntries = [];

    /// <summary>The drive asked for, or the one a disc was last put in. Null: whichever has a disc.</summary>
    public string? Chosen { get; private set; }

    /// <summary>The drive the page is about.</summary>
    public string? Current => Chosen ?? Disc?.Drive ?? _other?.Drive ?? DriveEntries.FirstOrDefault()?.Drive;

    /// <summary>What the page is headed: the drive's entry, or plainly "Audio CD" where there is no drive.</summary>
    public string Heading => DriveEntries.FirstOrDefault(e => e.Drive == Current)?.Name ?? Words.T("Audio CD");

    public bool HasDisc => Disc is not null;

    /// <summary>The DVD on the page can be played.</summary>
    public bool CanPlayDvd => _dvd is not null && Looking is null && Disc is null;

    /// <summary>The DVD on the page has menus of its own, so it can be played from its start or
    /// straight to its main video.</summary>
    public bool HasDvdMenus => CanPlayDvd && _dvdHasMenus;

    public bool CanQueue => CanPlay || CanPlayDvd;

    public bool ShowTracks => !CanPlayDvd;

    private string DvdName => _other?.Contents?.Name ?? Words.T("DVD");

    private string VideoName(DvdDisc dvd, DvdTitle title) =>
        title.Number == dvd.Main.Number ? Words.T("Main video") : Words.F("Video {0}", title.Number);

    /// <summary>One of the DVD's videos as a queue entry, the main one unless another is named.</summary>
    public QueueItem? DvdEntry(int? number = null)
    {
        if (_dvd is not { } dvd || _other?.Contents is not { } contents) return null;
        // Number 0 is the disc from its start, menus and all.
        if (number == 0)
        {
            var whole = WholeDisc();
            return new QueueItem(DvdAddress.Address(contents.Root, 0), whole.Title!) { Details = whole };
        }
        var title = number is null ? dvd.Disc.Main : dvd.Disc.Titles.FirstOrDefault(t => t.Number == number);
        if (title is null) return null;
        var details = DvdDetails(dvd.Disc, title);
        return new QueueItem(DvdAddress.Address(contents.Root, title.Number), details.Title) { Details = details };
    }

    private TrackDetails WholeDisc() => new(DvdName, null, Words.T("DVD"), TimeSpan.Zero);

    // The main video goes by the disc's own name.
    private TrackDetails DvdDetails(DvdDisc dvd, DvdTitle title) => new(
        title.Number == dvd.Main.Number ? DvdName : $"{DvdName} — {VideoName(dvd, title)}", null, Words.T("DVD"), title.Length);

    /// <summary>A drive can be opened whatever is in it, unless the page is about a disc seen before.</summary>
    public bool CanEject => HasDrive && Looking is null;

    /// <summary>The folder of the disc in a drive, where it is known: for stopping what plays from it.</summary>
    public string? FolderOf(string drive) =>
        _other is { } other && other.Drive == drive ? other.Contents?.Root
        : drive.EndsWith(':') ? drive + @"\" : null;

    /// <summary>The disc in the drive is the one on the page.</summary>
    public bool CanPlay => Disc is not null && Looking is null;

    public bool HasFiles => CanPlay && Files.Count > 0;
    public bool HasSeen => Seen.Count > 0;
    public bool ShowBack => Looking is not null && Disc is not null;

    /// <summary>Whether there is anything to show: a drive, or a disc seen before.</summary>
    public bool Available => HasDrive || Shelf.All.Count > 0;

    /// <summary>Looks for a change in the drives. A call while one is still going on waits for that one.</summary>
    public Task Check() => _check.IsCompleted ? _check = LookAtDrives() : _check;

    private async Task LookAtDrives()
    {
        var drives = Drives;
        var known = _units;
        var units = await Task.Run(() => drives.Drives().Select(d => (Drive: d,
            // What a drive is doesn't change, so it is asked once.
            Kind: known.Where(u => u.Drive == d).Select(u => (DriveKind?)u.Kind).FirstOrDefault() ?? drives.Kind(d),
            Mark: drives.Signature(d))).ToList());
        var any = units.Count > 0;
        // A disc put in while the app is open is the one to show.
        if (_looked && units.LastOrDefault(u => u.Mark is not null && !known.Contains(u)) is { Drive: { } fresh }) Chosen = fresh;
        if (units.All(u => u.Drive != Chosen)) Chosen = null;
        _units = units;
        var there = units.Where(u => u.Mark is not null && (Chosen is null || u.Drive == Chosen)).ToList();
        ListDrives();
        if (HasDrive != any)
        {
            HasDrive = any;
            OnPropertyChanged(nameof(Available));
        }
        var at = Chosen + ":" + string.Join('|', there.Select(f => f.Drive + " " + f.Mark));
        // A disc already in the drive when the app opens is not news.
        var first = !_looked;
        _looked = true;
        if (at == _at) return;
        _at = at;

        if (there.Count > 0) Status = Words.T("Reading the disc…");
        var disc = await Task.Run(() => there.Select(f => drives.Read(f.Drive)).FirstOrDefault(d => d is not null));
        _other = disc is null && there.Count > 0
            ? (there[0].Drive, await Task.Run(() => drives.Contents(there[0].Drive)))
            : null;
        _dvd = null;
        _dvdHasMenus = false;
        if (_other is { Contents: { Kind: DiscKind.Dvd } video } other && await Task.Run(() => DvdDisc.Read(video.Root)) is { } found)
        {
            _dvdHasMenus = await Task.Run(() => DvdStructure.Read(video.Root)?.HasMenus() == true);
            _dvd = (other.Drive, found);
        }
        OnPropertyChanged(nameof(Heading));
        if (disc?.Id == Disc?.Id && disc?.Drive == Disc?.Drive)
        {
            Show();
            if (!first && _dvd is { } put && there.Any(u => u.Drive == put.Drive && !known.Contains(u))) DvdInserted?.Invoke();
            return;
        }
        Disc = disc;
        _names = [];
        Looking = null;
        ListSeen();
        Show();
        Changed?.Invoke();
        if (disc is null) return;
        if (!first) Inserted?.Invoke(disc);

        var names = await ReadNames(disc.Drive, NameWait);
        if (Disc != disc) return;
        _names = names;
        if (there.Where(f => f.Drive == disc.Drive).Select(f => f.Mark).FirstOrDefault() is { } mark &&
            disc.Songs.Count > 0 && NameOf(disc, disc.Songs[0]).Album is { Length: > 0 } album)
        {
            _named[disc.Drive] = (mark, album);
            ListDrives();
        }
        Keep(disc);
        Show();
        Changed?.Invoke();
    }

    /// <summary>Turns the page to a drive, and reads what is in it.</summary>
    public async Task Choose(string drive)
    {
        Chosen = drive;
        Looking = null;
        // A look that is already going on was begun for another drive.
        await _check;
        _at = null;
        await Check();
        Show();
    }

    private void ListDrives()
    {
        var plain = _units.Select(u => (u.Drive, u.Kind, u.Mark, Word: Words.T(u.Kind switch
        {
            DriveKind.BluRay => "Blu-ray drive",
            DriveKind.Dvd => "DVD drive",
            _ => "CD drive"
        }))).ToList();
        var entries = plain.Select(u => new DriveEntry(u.Drive, u.Kind,
            _named.TryGetValue(u.Drive, out var disc) && disc.Mark == u.Mark ? disc.Name
            // Two alike are told apart by the system's name for each.
            : plain.Count(o => o.Kind == u.Kind) > 1 ? $"{u.Word} ({(Path.GetFileName(u.Drive) is { Length: > 0 } own ? own : u.Drive)})"
            : u.Word)).ToList();
        if (entries.SequenceEqual(DriveEntries)) return;
        DriveEntries = entries;
        OnPropertyChanged(nameof(Heading));
    }

    /// <summary>Opens a drive, the page's own unless another is named.</summary>
    public async Task<bool> Eject(string? drive = null)
    {
        if ((drive ?? Current) is not { } at) return false;
        var drives = Drives;
        if (!await Task.Run(() => drives.Eject(at)))
        {
            Status = Words.T("The disc couldn't be ejected.");
            return false;
        }
        if (Disc?.Drive == at)
        {
            Disc = null;
            _names = [];
        }
        if (_other?.Drive == at) _other = null;
        if (_dvd?.Drive == at) _dvd = null;
        _at = null;
        ListSeen();
        Show();
        Changed?.Invoke();
        return true;
    }

    public void Look(SeenDisc? disc)
    {
        // The disc in the drive is shown as itself.
        Looking = disc is not null && disc.Id != Disc?.Id ? disc : null;
        Show();
    }

    public void ForgetSeen()
    {
        Shelf.Clear();
        Looking = null;
        ListSeen();
        Show();
    }

    /// <summary>What is known about a track of the disc in the drive.</summary>
    public TrackDetails? DetailsOf(string location)
    {
        if (DvdAddress.TryParse(location, out var root, out var number))
            return number == 0 ? _dvd is not null && _other?.Contents?.Root == root ? WholeDisc() : null : _dvd is { } dvd && _other?.Contents?.Root == root && dvd.Disc.Titles.FirstOrDefault(t => t.Number == number) is { } video
                ? DvdDetails(dvd.Disc, video) : null;
        if (Disc?.Songs.FirstOrDefault(s => s.Location == location) is not { } song) return null;
        var (title, artist, album) = NameOf(Disc, song);
        return new TrackDetails(title ?? Words.F("Track {0}", song.Number), artist, album ?? Words.T("Audio CD"), song.Length);
    }

    /// <summary>The disc's tracks as queue entries.</summary>
    public List<QueueItem> Entries() => Disc?.Songs.Select(song =>
    {
        var details = DetailsOf(song.Location)!;
        return new QueueItem(song.Location, details.Title) { Details = details };
    }).ToList() ?? [];

    // The disc's own names first, then the ones seen on it before.
    private (string? Title, string? Artist, string? Album) NameOf(Disc disc, DiscSong song)
    {
        var at = disc.Songs.ToList().IndexOf(song);
        var own = at >= 0 && at < _names.Count ? _names[at] : null;
        var seen = Shelf.Find(disc.Id);
        var kept = seen?.Tracks.FirstOrDefault(t => t.Number == song.Number);
        return (own?.Title ?? kept?.Title, own?.Artist ?? kept?.Artist, own?.Album ?? seen?.Title);
    }

    private void Keep(Disc disc)
    {
        if (!Remember) return;
        var names = disc.Songs.Select(s => (Song: s, Name: NameOf(disc, s))).ToList();
        Shelf.Keep(new SeenDisc
        {
            Id = disc.Id,
            Title = names.Select(n => n.Name.Album).FirstOrDefault(a => a is not null),
            Artist = names.Select(n => n.Name.Artist).FirstOrDefault(a => a is not null),
            Seen = DateTime.UtcNow,
            Tracks = names.Select(n => new SeenTrack
            {
                Number = n.Song.Number, Title = n.Name.Title, Artist = n.Name.Artist, Seconds = n.Song.Length.TotalSeconds
            }).ToList()
        });
        ListSeen();
    }

    // The disc that is in is not one seen "before": it is the page itself.
    private void ListSeen() => Seen = Shelf.All.Where(d => d.Id != Disc?.Id).Select(d => new SeenRow(d, d.Title ?? Words.T("Audio CD"),
        string.Join(" — ", new[]
        {
            d.Artist, Words.F(d.Tracks.Count == 1 ? "{0} track" : "{0} tracks", d.Tracks.Count),
            d.Seen.ToLocalTime().ToString("d", CultureInfo.CurrentCulture)
        }.OfType<string>()))).ToList();

    /// <summary>Makes the page again from what is known.</summary>
    public void Show()
    {
        Videos = _dvd is { } shown && CanPlayDvd
            ? shown.Disc.Titles.Where(t => t.Number == shown.Disc.Main.Number || t.Length >= ShortestListed)
                .OrderByDescending(t => t.Number == shown.Disc.Main.Number).ThenBy(t => t.Number)
                .Select(t => new DvdRow(t.Number, VideoName(shown.Disc, t), MainViewModel.Clock(t.Length))).ToList()
            : [];
        if (Looking is { } old)
        {
            Title = old.Title ?? "";
            Rows = old.Tracks.Select(t => new DiscRow(t.Number, t.Title ?? Words.F("Track {0}", t.Number), t.Artist ?? "",
                MainViewModel.Clock(TimeSpan.FromSeconds(t.Seconds)))).ToList();
            Files = [];
            Status = Words.T("This disc isn't in the drive. Put it in to play it.");
        }
        else if (Disc is { } disc)
        {
            var details = disc.Songs.Select(s => (s.Number, Details: DetailsOf(s.Location)!)).ToList();
            // The page is already headed "Audio CD": only a disc's own name is said again.
            var album = details.Count > 0 ? details[0].Details.Album! : "";
            Title = album == Words.T("Audio CD") ? "" : album;
            Rows = details.Select(d => new DiscRow(d.Number, d.Details.Title!, d.Details.Artist ?? "", d.Details.Time)).ToList();
            Files = disc.Files.Select(f => new DiscFileRow(Path.GetFileName(f), f)).ToList();
            Status = "";
        }
        else
        {
            // The disc's own name stands above the line about it, apart from the drive's name.
            Title = _other?.Contents?.Name ?? "";
            Rows = [];
            Files = [];
            Status = Words.T(_other is not { } other ? "No disc in the drive." : other.Contents?.Kind switch
            {
                DiscKind.Dvd => _dvd is null ? "This DVD can't be played." : "This is a DVD.",
                DiscKind.BluRay => "This is a Blu-ray. Blu-rays can't be played yet.",
                DiscKind.Data => "This is a data disc. Open its files with Open file.",
                _ => "The disc in the drive can't be read."
            });
        }
        foreach (var name in new[]
                 {
                     nameof(HasDisc), nameof(CanPlay), nameof(HasFiles), nameof(HasSeen), nameof(ShowBack), nameof(Available),
                     nameof(Heading), nameof(CanEject), nameof(CanPlayDvd), nameof(HasDvdMenus), nameof(CanQueue), nameof(ShowTracks)
                 })
            OnPropertyChanged(name);
    }

    public void Retranslate()
    {
        ListDrives();
        ListSeen();
        Show();
    }
}
