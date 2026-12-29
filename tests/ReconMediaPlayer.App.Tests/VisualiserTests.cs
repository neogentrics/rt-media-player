using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App.Tests;

public sealed class VisualiserTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-drawn-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private SessionStore Store => new(Path.Combine(_folder, "data"));

    private string Tone()
    {
        var path = Path.Combine(_folder, "Made-up tone.wav");
        using var file = new BinaryWriter(File.Create(path));
        const int bytes = 48000 * 30 * 2;
        file.Write("RIFF"u8); file.Write(36 + bytes); file.Write("WAVEfmt "u8); file.Write(16); file.Write((short)1);
        file.Write((short)1); file.Write(48000); file.Write(96000); file.Write((short)2); file.Write((short)16);
        file.Write("data"u8); file.Write(bytes);
        for (var i = 0; i < 48000 * 30; i++) file.Write((short)Math.Round(Math.Sin(2 * Math.PI * 1000 * i / 48000.0) * 16000));
        return path;
    }

    private static async Task Until(VisualiserView view, Func<bool> done)
    {
        var waited = Stopwatch.StartNew();
        while (!done() && waited.Elapsed < TimeSpan.FromSeconds(20))
        {
            await Task.Delay(50);
            Dispatcher.UIThread.RunJobs();
            view.Tick();
        }
    }

    [AvaloniaFact]
    public async Task TheBarsFollowTheSoundAndCalmModeStopsThem()
    {
        Store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0", CalmVisuals = false });
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), Store);
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.Show();
        var model = (MainViewModel)window.DataContext!;
        model.Open([Tone()]);
        window.ShowVisualiser();
        Dispatcher.UIThread.RunJobs();
        var view = window.OpenVisualiser!.View;

        await Until(view, () => view.Shown.Any(b => b > 200));
        Assert.Contains(view.Shown, b => b > 200);

        model.CalmVisuals = true;
        view.Tick();
        for (var i = 0; i < 10; i++)
        {
            await Task.Delay(20);
            view.Tick();
        }
        Assert.All(view.Shown, b => Assert.Equal(0, b));

        model.CalmVisuals = false;
        await Until(view, () => view.Shown.Any(b => b > 200));
        Assert.Contains(view.Shown, b => b > 200);

        model.VisualStyleIndex = 2;
        window.OpenVisualiser!.Close();
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, Store.Load().VisualiserStyle);
        Assert.False(Store.Load().CalmVisuals);
    }

    [AvaloniaFact]
    public async Task WhereTheBarNamesTheSongTheDrawingHasThePage()
    {
        Store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0", CalmVisuals = false, ShowQueue = false });
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), Store);
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.Show();
        var model = (MainViewModel)window.DataContext!;
        var name = window.FindControl<StackPanel>("NameBlock")!;
        Assert.True(name.IsVisible);
        Assert.Equal(0, model.VisualColourIndex); // several colours unless chosen otherwise

        model.Open([Tone()]);
        var waited = Stopwatch.StartNew();
        while (window.StageView is null && waited.Elapsed < TimeSpan.FromSeconds(20))
        {
            await Task.Delay(50);
            Dispatcher.UIThread.RunJobs();
        }
        Assert.NotNull(window.StageView);
        Assert.False(name.IsVisible);
        var plate = window.FindControl<Border>("NowPlate")!;
        Assert.Null(plate.Background); // no words over it, so nothing covers the drawing
        Assert.True(window.StageView.Several());

        // Words being said are still shown, on a plate that keeps the drawing out from behind them.
        model.SpokenLine = "A made-up line.";
        Assert.NotNull(plate.Background);
        model.SpokenLine = "";
        Assert.Null(plate.Background);

        // Calm mode takes the drawing away, and the name comes back.
        model.CalmVisuals = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Null(window.StageView);
        Assert.True(name.IsVisible);
        model.CalmVisuals = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(name.IsVisible);

        // The Classic layout's bar has no name in it, so the page keeps it.
        model.LayoutIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.True(name.IsVisible);
        Assert.NotNull(plate.Background);

        model.VisualColourIndex = 1;
        Assert.False(window.StageView!.Several());
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.True(Store.Load().VisualiserInThemeColour);
    }

    [AvaloniaFact]
    public void WithNoMusicTheWindowPreviewsEachStyle()
    {
        var folder = Path.Combine(Path.GetTempPath(), "rmp-preview-" + Guid.NewGuid().ToString("N"));
        var store = new SessionStore(folder);
        store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0", CalmVisuals = false });
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), store);
        window.Show();
        window.ShowVisualiser();
        var view = window.OpenVisualiser!.View;

        view.Tick();
        var first = view.Shown.ToArray();
        for (var i = 0; i < 12; i++) view.Tick();
        Assert.Contains(view.Shown, b => b > 100);
        Assert.NotEqual(first, view.Shown);

        window.Model.CalmVisuals = true;
        view.Tick();
        Assert.All(view.Shown, b => Assert.Equal(0, b));
        window.Close();
        Directory.Delete(folder, true);
    }

    [AvaloniaFact]
    public void TheUsualLayoutHasAStopButtonAndPauseLooksDifferentFromPlay()
    {
        var folder = Path.Combine(Path.GetTempPath(), "rmp-stop-" + Guid.NewGuid().ToString("N"));
        var store = new SessionStore(folder);
        store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0" });
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), store);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.FindControl<Button>("StopButton")!.IsEffectivelyVisible);
        Assert.Contains("playing", window.FindControl<Button>("PauseButton")!.Classes);
        window.Close();
        Directory.Delete(folder, true);
    }
}
