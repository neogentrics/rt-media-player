using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.Core.Skins;

namespace ReconMediaPlayer.App.Tests;

public sealed class SkinWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-worn-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private SessionStore Store => new(Path.Combine(_folder, "data"));

    private MainWindow Open()
    {
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), Store);
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.Show();
        Run();
        return window;
    }

    private static void Run()
    {
        for (var i = 0; i < 3; i++) Dispatcher.UIThread.RunJobs();
    }

    private static void Close(MainWindow window)
    {
        window.Close();
        Run();
    }

    private static MainViewModel Model(MainWindow window) => (MainViewModel)window.DataContext!;

    private static void Press(SkinWindow skin, string part)
    {
        skin.Part(part)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Run();
    }

    // A first run has the tutorial's question; these are people who have been here before.
    private void Settled() => Store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0" });

    [AvaloniaTheory]
    [InlineData("stock:modern")]
    [InlineData("stock:classic")]
    [InlineData("stock:mini")]
    public void EveryStockSkinIsWornAndTakenOff(string id)
    {
        Settled();
        var window = Open();

        Model(window).SkinChoice = id;
        Run();

        Assert.True(window.OpenSkin is not null, Model(window).Message);
        Assert.False(window.IsVisible);
        var skin = window.OpenSkin!;
        Assert.Equal(id == MainWindow.MiniPlayer, skin.Topmost);
        Assert.NotNull(skin.Part("plain"));

        Press(skin, "plain");
        Assert.Null(window.OpenSkin);
        Assert.True(window.IsVisible);
        Assert.Equal("", Model(window).SkinChoice);
        Close(window);
    }

    // Run on every system, though only Windows cuts its window to it.
    [Fact]
    public void TheClassicOutlineLeavesItsCornersOut()
    {
        using var stream = typeof(MainWindow).Assembly.GetManifestResourceStream("skins/classic.reconskin")!;
        var rows = SkinWindow.Outline(ReconSkin.Load(stream), 1);
        bool Covered(int x, int y) => rows.Any(r => x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom);

        Assert.True(Covered(260, 135)); // the middle
        Assert.True(Covered(432, 6)); // the top of the speaker pod
        Assert.False(Covered(2, 2)); // beside the pod, above the body
        Assert.False(Covered(2, 267)); // a rounded corner
        Assert.False(Covered(516, 2));
    }

    [AvaloniaFact]
    public void TheSkinComesBackAtTheNextStartAndEscLeavesIt()
    {
        Settled();
        var window = Open();
        Model(window).SkinChoice = "stock:modern";
        Run();
        Press(window.OpenSkin!, "close");
        Assert.False(window.IsVisible);

        window = Open();
        Assert.NotNull(window.OpenSkin);

        window.OpenSkin!.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
        Run();
        Assert.Null(window.OpenSkin);
        Assert.True(window.IsVisible);
        Close(window);
        Assert.Equal("", Store.Load().Skin);
    }

    [AvaloniaFact]
    public void TheButtonsWorkThePlayer()
    {
        Settled();
        var window = Open();
        var model = Model(window);
        model.SkinChoice = "stock:modern";
        Run();

        Press(window.OpenSkin!, "mute");
        Press(window.OpenSkin!, "shuffle");

        Assert.True(model.Muted);
        Assert.True(model.Shuffle);
        Close(window);
    }

    [AvaloniaFact]
    public void TheMiniPlayerGoesBackToWhatWasWornBefore()
    {
        Settled();
        var window = Open();
        var model = Model(window);
        model.SkinChoice = "stock:classic";
        Run();

        window.ToggleMiniPlayer();
        Run();
        Assert.Equal(MainWindow.MiniPlayer, model.SkinChoice);

        window.ToggleMiniPlayer();
        Run();
        Assert.Equal("stock:classic", model.SkinChoice);
        Close(window);
    }

    [AvaloniaFact]
    public void ABadSkinLeavesThePlainWindowAndSaysWhy()
    {
        var bad = Path.Combine(_folder, "data", "skins", "bad.reconskin");
        Directory.CreateDirectory(Path.GetDirectoryName(bad)!);
        File.WriteAllText(bad, "not a zip");
        Store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0", Skin = "file:bad.reconskin" });

        var window = Open();

        Assert.Null(window.OpenSkin);
        Assert.True(window.IsVisible);
        Assert.Contains("damaged", Model(window).Message);
        Close(window);
    }
}
