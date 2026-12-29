using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App.Tests;

/// <summary>A DVD with menus in the window: it starts by itself, and its menus answer the mouse and
/// the keys. The disc is the small made-up one the engine's tests use.</summary>
public sealed class DvdMenuWindowTests : IDisposable
{
    private static readonly string DiscFolder = Path.Combine(AppContext.BaseDirectory, "Discs", "menu-disc");
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-dvd-window-").FullName;
    private readonly Tray _tray = new();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    // A drive that starts empty; the test puts the disc in.
    private sealed class Tray : IDiscDrives
    {
        public bool In { get; set; }
        public IReadOnlyList<string> Drives() => ["E:"];
        public DriveKind Kind(string drive) => DriveKind.Dvd;
        public string? Signature(string drive) => In ? "1" : null;
        public Disc? Read(string drive) => null;
        public DiscContents? Contents(string drive) => new(DiscKind.Dvd, "HOME_MADE_FILM", DiscFolder);
        public bool Eject(string drive)
        {
            In = false;
            return true;
        }
    }

    [AvaloniaFact]
    public async Task ADvdPutInStartsByItselfAndItsMenusAnswerKeysAndTheMouse()
    {
        var (window, model) = Open();
        var engine = model.Engine;
        var waiting = Path.Combine(_folder, "lined-up.mp3");
        File.WriteAllBytes(waiting, []);
        model.Queue.Add([new QueueItem(waiting, "Lined up")]);
        await model.Discs.Check();

        _tray.In = true;
        await model.Discs.Check();

        // What was lined up stays; the disc is added after it and played.
        Assert.Equal([waiting, DvdAddress.Address(DiscFolder, 0)], model.Queue.Items.Select(i => i.Path));
        Assert.True(model.Discs.HasDvdMenus);
        await Until(() => engine.Menu?.Buttons?.Buttons.Count == 2 && model.HasPicture);

        window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        Assert.Equal(2, engine.Menu!.Chosen);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await Until(() => engine.Menu?.Buttons?.Buttons.Count == 3);

        // Scene 2, with the mouse: its place in the picture, found on the screen.
        var video = window.FindControl<VideoView>("Video")!;
        await Until(() => video.Bounds.Width > 0);
        Dispatcher.UIThread.RunJobs();
        var picture = new Size(720 * engine.PixelAspect, 480);
        var drawn = picture * Math.Min(video.Bounds.Width / picture.Width, video.Bounds.Height / picture.Height);
        var place = new Point((video.Bounds.Width - drawn.Width) / 2 + 520.0 / 720 * drawn.Width,
            (video.Bounds.Height - drawn.Height) / 2 + 330.0 / 480 * drawn.Height);
        var onWindow = video.TranslatePoint(place, window)!.Value;
        window.MouseMove(onWindow);
        Assert.Equal(2, engine.Menu!.Chosen);
        window.MouseDown(onWindow, MouseButton.Left);
        window.MouseUp(onWindow, MouseButton.Left);

        await Until(() => engine.Menu is null && engine.Position > TimeSpan.FromSeconds(5));
        Assert.Equal("HOME_MADE_FILM", model.Title);
        // The disc's menu and back, on the D key.
        window.KeyPressQwerty(PhysicalKey.D, RawInputModifiers.None);
        await Until(() => engine.Menu is not null);
        window.KeyPressQwerty(PhysicalKey.D, RawInputModifiers.None);
        await Until(() => engine.Menu is null && engine.Position > TimeSpan.FromSeconds(5));
        Assert.Empty(model.Library.Recent);

        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task ThePlayButtonsPlayTheMenusOrGoStraightToTheFilmAndStartingByItselfCanBeOff()
    {
        var (window, model) = Open();
        model.StartDvds = false;
        await model.Discs.Check();
        _tray.In = true;
        await model.Discs.Check();

        Assert.Empty(model.Queue.Items);
        var view = window.FindControl<LibraryView>("LibraryPages")!.FindControl<DiscView>("DiscPage")!;
        var film = view.FindControl<Button>("PlayDvdFilmButton")!;
        Assert.True(film.IsVisible);

        film.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(DvdAddress.Address(DiscFolder, 2), Assert.Single(model.Queue.Items).Path);
        Assert.False(model.Engine.OnDiscWithMenus);

        view.FindControl<Button>("PlayDvdButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(DvdAddress.Address(DiscFolder, 0), Assert.Single(model.Queue.Items).Path);
        await Until(() => model.Engine.OnDiscWithMenus && model.Engine.Menu is not null);

        await model.EjectDisc();
        Assert.Equal(PlayerState.Stopped, model.Engine.State);
        Assert.Null(model.Engine.Menu);
        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private (MainWindow, MainViewModel) Open()
    {
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), new SessionStore(Path.Combine(_folder, "data")));
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        var model = (MainViewModel)window.DataContext!;
        model.Discs.Drives = _tray;
        model.Discs.ReadNames = (_, _) => Task.FromResult<IReadOnlyList<DiscName>>([]);
        window.Show();
        return (window, model);
    }

    private static async Task Until(Func<bool> condition)
    {
        var end = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            await Task.Delay(20);
        }
    }
}
