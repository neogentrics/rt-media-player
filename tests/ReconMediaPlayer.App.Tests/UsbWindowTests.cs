using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Library;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.App.Tests;

public sealed class UsbWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-usb-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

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
    public async Task APluggedDriveIsListedPlayedFromAndGoesAway()
    {
        var root = Directory.CreateDirectory(Path.Combine(_folder, "stick", "Music")).Parent!.FullName;
        MediaFactory.WriteWav(Path.Combine(root, "Music", "Road Song.wav"), seconds: 2);
        IReadOnlyList<UsbDrive> plugged = [new(root, "CAR STICK")];
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), new SessionStore(Path.Combine(_folder, "data")));
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        var model = (MainViewModel)window.DataContext!;
        var library = model.Library;
        library.FindDrives = () => plugged;
        window.Show();
        var buttons = window.FindControl<StackPanel>("UsbButtons")!;

        await library.CheckDrives();
        await Until(() => buttons.Children.Count == 1);
        Assert.Equal("CAR STICK", AutomationProperties.GetName(buttons.Children[0]));

        window.ShowPage(LibraryPageKind.Drive);
        await library.OpenDrive(library.Plugged[0]);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("CAR STICK", library.Heading);
        Assert.Equal("Road Song", Assert.Single(library.Songs).Title);
        Assert.True(library.CanPlayListed);
        model.PlayEntries(LibraryViewModel.Entries(library.Songs.Select(r => r.Item)), 0);
        await Until(() => model.IsPlaying);

        plugged = [];
        await library.CheckDrives();
        await library.CheckDrives();
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(buttons.Children);
        Assert.Equal(LibraryPageKind.Home, library.Page);

        window.Close();
        Dispatcher.UIThread.RunJobs();
    }
}
