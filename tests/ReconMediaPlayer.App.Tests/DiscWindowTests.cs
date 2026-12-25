using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.App.Tests;

public sealed class DiscWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-cd-").FullName;
    private IReadOnlyList<DiscName> _names =
    [
        new("Paper Boats", "The Invented", "Made Up Songs"),
        new("Tin Lanterns", "The Invented", "Made Up Songs"),
        new(null, null, "Made Up Songs")
    ];

    // Milliseconds the drive takes to answer.
    private int _delay;

    // Other drives than the usual one, for a test to set before the window opens.
    private IDiscDrives? _drives;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Volumes => Directory.CreateDirectory(Path.Combine(_folder, "volumes")).FullName;

    // A drive whose "eject" takes the folder away, as taking a disc out would.
    private sealed class Drive(string volumes, int delay, params string[] files) : IDiscDrives
    {
        private readonly MacDiscDrives _inner = new(volumes);

        public IReadOnlyList<string> Drives()
        {
            Thread.Sleep(delay);
            return _inner.Drives();
        }

        public string? Signature(string drive) => _inner.Signature(drive);
        public Disc? Read(string drive) => _inner.Read(drive) is { } disc ? disc with { Files = files } : null;

        public bool Eject(string drive)
        {
            Directory.Move(drive, Path.Combine(Path.GetDirectoryName(volumes)!, "out-" + Guid.NewGuid().ToString("N")));
            return true;
        }
    }

    private MainWindow Open(params string[] files)
    {
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), new SessionStore(Path.Combine(_folder, "data")));
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        var discs = ((MainViewModel)window.DataContext!).Discs;
        discs.Drives = _drives ?? new Drive(Volumes, _delay, files);
        discs.ReadNames = (_, _) => Task.FromResult(_names);
        window.Show();
        return window;
    }

    private static void Close(MainWindow window)
    {
        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task Until(Func<bool> condition)
    {
        var end = DateTime.UtcNow.AddSeconds(20);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            await Task.Delay(20);
        }
    }

    [AvaloniaFact]
    public async Task ADiscIsListedPlayedEjectedAndRemembered()
    {
        TestDisc.Make(Volumes, "Audio CD", 6, 4, 3);
        var window = Open();
        var model = (MainViewModel)window.DataContext!;
        var discs = model.Discs;

        await Until(() => discs.Rows.Count == 3 && discs.Rows[0].Title == "Paper Boats");
        // The one drive's entry takes the disc's name.
        await Until(() => Entries(window) is ["Made Up Songs"]);
        Assert.Equal("Made Up Songs", discs.Title);
        Assert.Equal(["Paper Boats", "Tin Lanterns", "Track 3"], discs.Rows.Select(r => r.Title));

        window.ShowPage(LibraryPageKind.Discs);
        Dispatcher.UIThread.RunJobs();
        model.PlayDisc(start: 1);

        await Until(() => model.IsPlaying);
        Assert.Equal("Tin Lanterns", model.Title);
        Assert.Equal("The Invented — Made Up Songs", model.Details);
        Assert.Equal(3, model.Queue.Items.Count);

        await model.EjectDisc();

        Assert.False(discs.HasDisc);
        Assert.Empty(discs.Rows);
        await Until(() => !model.IsPlaying);
        var seen = Assert.Single(discs.Seen);
        Assert.Equal("Made Up Songs", seen.Title);

        discs.Look(seen.Disc);

        Assert.False(discs.CanPlay);
        Assert.Equal(["Paper Boats", "Tin Lanterns", "Track 3"], discs.Rows.Select(r => r.Title));
        Close(window);
    }

    [AvaloniaFact]
    public async Task NamesSeenOnceAreUsedAgain()
    {
        var disc = TestDisc.Make(Volumes, "Audio CD", 2, 2, 2);
        var window = Open();
        var discs = ((MainViewModel)window.DataContext!).Discs;
        await Until(() => discs.Rows.Count == 3 && discs.Rows[0].Title == "Paper Boats");
        Close(window);

        // A worn disc whose names can't be read this time.
        _names = [];
        window = Open();
        discs = ((MainViewModel)window.DataContext!).Discs;

        await Until(() => discs.Rows.Count == 3);
        Assert.Equal("Paper Boats", discs.Rows[0].Title);
        Assert.True(Directory.Exists(disc));
        Close(window);
    }

    [AvaloniaFact]
    public async Task ADiscPutInIsNoticedAndItsFilesAreShown()
    {
        var extra = Path.Combine(_folder, "extra.wav");
        MediaFactory.WriteWav(extra, seconds: 1);
        // A slow drive: the window's first look is still going on when the disc is made.
        _delay = 300;
        var window = Open(extra);
        var model = (MainViewModel)window.DataContext!;
        var discs = model.Discs;
        await discs.Check();
        Assert.False(discs.HasDisc);
        Assert.Empty(Entries(window));

        TestDisc.Make(Volumes, "Audio CD", 2, 2, 2);
        await Until(() => discs.HasDisc || Poll());

        await Until(() => model.Library.Page == LibraryPageKind.Discs);
        Assert.Equal("extra.wav", Assert.Single(discs.Files).Name);
        Assert.True(discs.HasFiles);
        Close(window);

        bool Poll()
        {
            _ = discs.Check();
            return false;
        }
    }

    private static List<string?> Entries(MainWindow window) =>
        window.FindControl<StackPanel>("DriveButtons")!.Children.OfType<Grid>()
            .Select(row => AutomationProperties.GetName(row.Children[0])).ToList();

    // Two drives, of the kinds given; a disc can be in either.
    private sealed class Pair(string first, string second) : IDiscDrives
    {
        public IReadOnlyList<string> Drives() => [first, second];
        public DriveKind Kind(string drive) => drive == first ? DriveKind.Cd : DriveKind.BluRay;
        public string? Signature(string drive) => new MacDiscDrives().Signature(drive);
        public Disc? Read(string drive) => new MacDiscDrives().Read(drive);
        public bool Eject(string drive) => false;
    }

    [AvaloniaFact]
    public async Task EachDriveHasItsOwnEntryAndPage()
    {
        var full = TestDisc.Make(Volumes, "Audio CD", 2, 2, 2);
        var empty = Path.Combine(_folder, "empty");
        _drives = new Pair(empty, full);
        var window = Open();
        var model = (MainViewModel)window.DataContext!;
        var discs = model.Discs;

        await Until(() => Entries(window) is ["CD drive", "Made Up Songs"]);

        window.ShowPage(LibraryPageKind.Discs);
        await discs.Choose(empty);
        Assert.False(discs.HasDisc);
        Assert.Equal("CD drive", model.Library.Heading);

        await discs.Choose(full);
        Assert.Equal(3, discs.Rows.Count);
        await Until(() => model.Library.Heading == "Made Up Songs");
        Close(window);
    }

    // A drive with something in it that is not an Audio CD, or with nothing.
    private sealed class Other(DiscContents? contents, bool empty = false) : IDiscDrives
    {
        public List<string> Ejected { get; } = [];
        public IReadOnlyList<string> Drives() => ["E:"];
        public DriveKind Kind(string drive) => DriveKind.BluRay;
        public string? Signature(string drive) => empty || Ejected.Count > 0 ? null : "1";
        public Disc? Read(string drive) => null;
        public DiscContents? Contents(string drive) => contents;

        public bool Eject(string drive)
        {
            Ejected.Add(drive);
            return true;
        }
    }

    [AvaloniaTheory]
    [InlineData(DiscKind.Dvd, "This DVD can't be played.")]
    [InlineData(DiscKind.BluRay, "This is a Blu-ray. Blu-rays can't be played yet.")]
    [InlineData(DiscKind.Data, "This is a data disc. Open its files with Open file.")]
    public async Task ADiscThatIsNotAnAudioCdIsNamedAndCanBeEjected(DiscKind kind, string said)
    {
        var drives = new Other(new DiscContents(kind, "HOLIDAY_FILM", _folder));
        _drives = drives;
        var window = Open();
        var discs = ((MainViewModel)window.DataContext!).Discs;

        await Until(() => discs.Status == said);
        Assert.Equal("HOLIDAY_FILM", discs.Title);
        // The drive keeps its own name, so the two are not taken for each other.
        Assert.Equal(["Blu-ray drive"], Entries(window));
        Assert.True(discs.CanEject);
        var eject = (Button)window.FindControl<StackPanel>("DriveButtons")!.Children.OfType<Grid>().Single().Children[1];
        Assert.Equal("Eject Blu-ray drive", AutomationProperties.GetName(eject));

        eject.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        await Until(() => discs.Status == "No disc in the drive.");
        Assert.Equal(["E:"], drives.Ejected);
        Assert.Equal("", discs.Title);
        Close(window);
    }

    [AvaloniaFact]
    public async Task ADvdIsNamedPlaysWithOnePressAndStopsWhenEjected()
    {
        // A short clip, the film and an extra: the film is the longest.
        TestDvd.Write(Path.Combine(_folder, "VIDEO_TS"),
            [new TestDvd.Cell(0, 1, 5)], [new TestDvd.Cell(0, 1, 90)], [new TestDvd.Cell(0, 1, 30)]);
        var drives = new Other(new DiscContents(DiscKind.Dvd, "HOLIDAY_FILM", _folder));
        _drives = drives;
        var window = Open();
        var model = (MainViewModel)window.DataContext!;
        var discs = model.Discs;
        await Until(() => discs.CanPlayDvd);

        Assert.Equal("HOLIDAY_FILM", discs.Title);
        Assert.Equal("This is a DVD.", discs.Status);
        Assert.Equal(["Main video", "Video 3"], discs.Videos.Select(v => v.Name));
        var view = window.FindControl<LibraryView>("LibraryPages")!.FindControl<DiscView>("DiscPage")!;
        var play = view.FindControl<Button>("PlayDvdButton")!;
        Assert.True(play.IsVisible);
        Assert.False(view.FindControl<Button>("PlayDiscButton")!.IsVisible);

        play.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        var item = Assert.Single(model.Queue.Items);
        Assert.Equal(DvdAddress.Address(_folder, 2), item.Path);
        Assert.Equal("HOLIDAY_FILM", item.Title);
        Assert.Empty(model.Library.Recent);

        await model.EjectDisc();

        Assert.Equal(["E:"], drives.Ejected);
        Assert.Equal(PlayerState.Stopped, model.Engine.State);
        await Until(() => !discs.CanPlayDvd);
        Assert.Empty(discs.Videos);
        Close(window);
    }

    [AvaloniaFact]
    public async Task AnEmptyDriveSaysSoAndAnUnreadableDiscIsNotCalledEmpty()
    {
        _drives = new Other(null, empty: true);
        var window = Open();
        var discs = ((MainViewModel)window.DataContext!).Discs;
        await Until(() => discs.HasDrive);
        await discs.Check();
        Assert.Equal("No disc in the drive.", discs.Status);
        Close(window);

        _drives = new Other(null);
        window = Open();
        discs = ((MainViewModel)window.DataContext!).Discs;
        await Until(() => discs.Status == "The disc in the drive can't be read.");
        Close(window);
    }

    [AvaloniaFact]
    public async Task RememberingTurnedOffForgetsDiscs()
    {
        TestDisc.Make(Volumes, "Audio CD", 2, 2, 2);
        var window = Open();
        var model = (MainViewModel)window.DataContext!;
        await Until(() => model.Discs.Shelf.All.Count == 1);
        // The disc that is in is not listed as one seen before.
        Assert.Empty(model.Discs.Seen);

        model.RememberRecent = false;

        Assert.Empty(model.Discs.Shelf.All);
        Close(window);
    }
}
