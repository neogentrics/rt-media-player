using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ReconMediaPlayer.App.Updates;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.App.Tests;

public sealed class SaveOnCloseTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-save-").FullName;
    private int _asked;
    private string? _answer;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string In(string name) => Path.Combine(_folder, name);

    private string Song(string name)
    {
        var path = In(name);
        if (!File.Exists(path)) MediaFactory.WriteWav(path, seconds: 30);
        return path;
    }

    // The save box is answered with _answer; nothing set means Cancel.
    private MainWindow Open(bool remember = false, IUpdater? updater = null)
    {
        var store = remember ? new SessionStore(In("data")) : null;
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), store, updater: updater);
        window.PickPlaylistPath = () =>
        {
            _asked++;
            return Task.FromResult(_answer);
        };
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.Show();
        return window;
    }

    private static bool Closes(MainWindow window)
    {
        var closed = false;
        window.Closed += (_, _) => closed = true;
        window.Close();
        Dispatcher.UIThread.RunJobs();
        return closed || !window.IsVisible;
    }

    private string List(string name, params string[] songs)
    {
        var path = In(name);
        File.WriteAllLines(path, songs.Select(Path.GetFileName)!);
        return path;
    }

    [AvaloniaFact]
    public void OpeningSomethingToPlayItNeverAsks()
    {
        var list = List("list.m3u8", Song("one.wav"), Song("two.wav"));
        var before = File.ReadAllBytes(list);
        foreach (var opened in new[] { Song("one.wav"), list, _folder })
        {
            var window = Open();
            window.Model.Open([opened]);
            Assert.True(Closes(window));
        }
        var empty = Open();
        Assert.True(Closes(empty));
        Assert.Equal(0, _asked);
        Assert.Equal(before, File.ReadAllBytes(list));
    }

    [AvaloniaFact]
    public void AChangedPlaylistIsSavedOnClosingWithoutAsking()
    {
        var list = List("list.m3u8", Song("one.wav"));
        var window = Open();
        window.Model.Open([list]);
        window.Model.Add([Song("two.wav")]);

        Assert.True(Closes(window));

        Assert.Equal(0, _asked);
        Assert.Contains("two.wav", File.ReadAllText(list));
    }

    [AvaloniaFact]
    public void APlaylistThatWasNeverAFileAsksWhereAndCancelKeepsTheAppOpen()
    {
        var window = Open();
        window.Model.Add([Song("one.wav")]);

        Assert.False(Closes(window));
        Assert.Equal(1, _asked);
        Assert.Contains("isn't saved yet", window.Model.Message);

        _answer = In("mine.m3u8");
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.IsVisible);
        Assert.Contains("one.wav", File.ReadAllText(_answer));
    }

    [AvaloniaFact]
    public void ClearingThePlaylistLetsItClose()
    {
        var window = Open();
        window.Model.Add([Song("one.wav")]);
        window.Model.ClearQueueCommand.Execute(null);

        Assert.True(Closes(window));
        Assert.Equal(0, _asked);
    }

    [AvaloniaFact]
    public void ExitFromTheMenuIsClosingToo()
    {
        var window = Open();
        window.Model.Add([Song("one.wav")]);
        var exit = window.FindControl<MenuItem>("FileMenu")!.ItemsSource!.OfType<MenuItem>().Single(i => (string)i.Header! == "E_xit");

        exit.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.IsVisible);
        Assert.Equal(1, _asked);
        window.Model.ClearQueueCommand.Execute(null);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFileChangedOutsideIsNotWrittenOver(bool gone)
    {
        var list = List("list.m3u8", Song("one.wav"));
        var window = Open();
        window.Model.Open([list]);
        window.Model.Add([Song("two.wav")]);
        if (gone) File.Delete(list);
        else File.WriteAllText(list, "someone else's\n");

        Assert.False(Closes(window));

        Assert.Contains("outside this app", window.Model.Message);
        Assert.Equal(!gone, File.Exists(list));
        if (!gone) Assert.Equal("someone else's\n", File.ReadAllText(list));
        Assert.Equal(0, _asked); // Keep it open: no save box

        // Save as: another file, and then it closes.
        window.OfferSaveAs = _ => Task.FromResult(true);
        _answer = In("other.m3u8");
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.IsVisible);
        Assert.Contains("two.wav", File.ReadAllText(_answer));
    }

    [AvaloniaFact]
    public void AFailingSaveKeepsTheAppOpen()
    {
        var window = Open();
        window.Model.Add([Song("one.wav")]);
        _answer = In(Path.Combine("no such folder", "list.m3u8"));

        Assert.False(Closes(window));
        Assert.Contains("Couldn't save the playlist", window.Model.Message);
        window.Model.ClearQueueCommand.Execute(null);
        window.Close();
    }

    [AvaloniaFact]
    public void APlaylistIsNeverSavedOverASoundOrAVideo()
    {
        var song = Song("one.wav");
        var before = File.ReadAllBytes(song);
        var window = Open();
        window.Model.Add([song]);
        _answer = song;

        Assert.False(Closes(window));
        Assert.False(window.Model.Save(song));

        Assert.Equal(before, File.ReadAllBytes(song));
        window.Model.ClearQueueCommand.Execute(null);
        window.Close();
    }

    [AvaloniaFact]
    public void OpeningSomethingElseWaitsForTheChangedPlaylist()
    {
        var window = Open();
        window.Model.Add([Song("one.wav")]);

        window.Model.Open([Song("two.wav")]);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("one.wav", Path.GetFileName(window.Model.Queue.Items.Single().Path));

        window.Model.AddressText = "http://example.invalid/radio";
        window.Model.OpenAddress();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("one.wav", Path.GetFileName(window.Model.Queue.Items.Single().Path));

        _answer = In("mine.m3u8");
        window.Model.Open([Song("two.wav")]);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("two.wav", Path.GetFileName(window.Model.Queue.Items.Single().Path));
        Assert.Contains("one.wav", File.ReadAllText(_answer));
        Assert.True(Closes(window));
    }

    [AvaloniaFact]
    public void TheNextRunStartsEmptyAndTheSavedPlaylistIsUntouched()
    {
        var list = List("list.m3u8", Song("one.wav"));
        var window = Open(remember: true);
        window.Model.Open([list]);
        Assert.True(Closes(window));

        var written = File.ReadAllText(list);

        var again = Open(remember: true);
        Assert.Empty(again.Model.Queue.Items);
        // What is put in now is a new playlist, not the old file's: nothing is written over it.
        again.Model.Add([Song("two.wav")]);
        Assert.False(Closes(again));
        Assert.Equal(1, _asked);
        Assert.Equal(written, File.ReadAllText(list));
        again.Model.ClearQueueCommand.Execute(null);
        Assert.True(Closes(again));
    }

    [AvaloniaFact]
    public async Task RestartingToUpdateWaitsForThePlaylist()
    {
        var updater = new CountingUpdater();
        var window = Open(updater: updater);
        await window.Model.LookForUpdate(asked: false);
        window.Model.Add([Song("one.wav")]);

        window.RestartToUpdate();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, updater.Restarts);

        _answer = In("mine.m3u8");
        window.RestartToUpdate();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, updater.Restarts);
        Assert.True(Closes(window));
    }

    private sealed class CountingUpdater : IUpdater
    {
        public string? Version => "1.0.0";
        public int Restarts;
        public Task<string?> FetchAsync() => Task.FromResult<string?>("9.0.0");
        public void RestartAndInstall() => Restarts++;
        public void InstallAfterExit() { }
    }

    [AvaloniaFact]
    public void MutingPutsTheSliderAtNothingAndUnmutingPutsItBack()
    {
        var window = Open();
        var slider = window.FindControl<Slider>("VolumeSlider")!;
        window.Model.Volume = 60;

        window.Model.Muted = true;
        Assert.Equal(0, slider.Value);
        window.Model.Muted = false;
        Assert.Equal(60, slider.Value);

        window.Model.Muted = true;
        slider.Value = 30; // dragged up
        Assert.False(window.Model.Muted);
        Assert.Equal(30, window.Model.Volume);

        window.Model.Muted = true;
        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        Assert.False(window.Model.Muted);
        Assert.Equal(35, slider.Value);
        window.Close();
    }

    [AvaloniaFact]
    public void TheSideBarShowsThePlaylistPageWhenQBringsThePlaylistUp()
    {
        var window = Open();
        var now = window.FindControl<Button>("NowButton")!;
        var playlist = window.FindControl<Button>("PlaylistViewButton")!;
        Assert.Contains("on", now.Classes);

        window.KeyPressQwerty(PhysicalKey.Q, RawInputModifiers.None);
        Assert.Contains("on", now.Classes);
        window.KeyPressQwerty(PhysicalKey.Q, RawInputModifiers.None);
        Assert.Contains("on", playlist.Classes);
        Assert.DoesNotContain("on", now.Classes);
        Assert.True(window.FindControl<Control>("QueuePanel")!.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void BackFromCompactTheWindowIsMaximizedAsBefore()
    {
        var window = Open();
        window.WindowState = WindowState.Maximized;

        window.Model.LayoutIndex = (int)PlayerLayout.Compact;
        Assert.Equal(WindowState.Normal, window.WindowState);
        window.Model.LayoutIndex = (int)PlayerLayout.Library;

        Assert.Equal(WindowState.Maximized, window.WindowState);
        window.Close();
    }
}
