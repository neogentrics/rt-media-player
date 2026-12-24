using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.App.Tests;

public sealed class SoundWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-eq-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private SessionStore Store => new(Path.Combine(_folder, "data"));

    private MainWindow Open()
    {
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), Store);
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void Close(MainWindow window)
    {
        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private static MainViewModel Model(MainWindow window) => (MainViewModel)window.DataContext!;

    [AvaloniaFact]
    public void MovingASliderTurnsTheEqualiserOnAndItIsKept()
    {
        var window = Open();
        var model = Model(window);
        Assert.False(model.EqualiserOn);
        Assert.Equal(11, model.Bands.Count);

        model.Bands[3].Value = 6;
        Assert.True(model.EqualiserOn);
        Assert.Equal(-1, model.PresetIndex);
        Close(window);

        window = Open();
        model = Model(window);
        Assert.True(model.EqualiserOn);
        Assert.Equal(6, model.Bands[3].Value);
        Close(window);
    }

    [AvaloniaFact]
    public void APresetMovesTheSlidersAndFlatPutsThemBack()
    {
        var window = Open();
        var model = Model(window);

        model.PresetIndex = model.PresetNames.ToList().IndexOf("Rock");

        Assert.True(model.EqualiserOn);
        Assert.Contains(model.Bands, b => b.Value != 0);

        model.FlattenEqualiser();
        Assert.All(model.Bands, b => Assert.Equal(0, b.Value));
        Close(window);
    }

    [AvaloniaFact]
    public void AFileCanHaveItsOwnSetting()
    {
        var one = Path.Combine(_folder, "one.wav");
        var two = Path.Combine(_folder, "two.wav");
        MediaFactory.WriteWav(one, 5);
        MediaFactory.WriteWav(two, 5);
        var window = Open();
        var model = Model(window);
        model.Bands[1].Value = 2;
        model.Open([one, two]);
        Dispatcher.UIThread.RunJobs();
        Assert.True(model.CanChooseForFile);

        model.ThisFileOnly = true;
        model.Bands[1].Value = 9;
        model.NextCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(model.ThisFileOnly);
        Assert.Equal(2, model.Bands[1].Value);

        model.PreviousCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(model.ThisFileOnly);
        Assert.Equal(9, model.Bands[1].Value);
        Close(window);
    }

    [AvaloniaFact]
    public void TheEqualiserWindowShowsElevenSlidersAndCloses()
    {
        var window = Open();
        var equaliser = new EqualiserWindow(Model(window));
        equaliser.Show(window);
        Dispatcher.UIThread.RunJobs();

        var sliders = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(equaliser).OfType<Slider>().ToList();
        Assert.Equal(11, sliders.Count);
        sliders[5].Value = 4;
        Assert.True(Model(window).EqualiserOn);

        equaliser.FindControl<Button>("FlatButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(0, Model(window).Bands[5].Value);
        equaliser.FindControl<Button>("CloseButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Close(window);
    }

    [AvaloniaFact]
    public async Task MeasuringAFolderSaysWhatItDid()
    {
        var music = Directory.CreateDirectory(Path.Combine(_folder, "music")).FullName;
        MediaFactory.WriteWav(Path.Combine(music, "song.wav"), 2);
        var window = Open();
        var model = Model(window);

        var measuring = model.MeasureFolder(music);
        for (var i = 0; i < 300 && !measuring.IsCompleted; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(50);
        }
        await measuring;
        Dispatcher.UIThread.RunJobs();

        Assert.False(model.IsMeasuring);
        Assert.Equal("Loudness measured for 1 files.", model.Message);
        Close(window);
    }
}
