using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.Core.Suite.Link;

namespace ReconMediaPlayer.App.Tests;

public sealed class AppLinkWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-w-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Presence => Path.Combine(_folder, "s", "rt-media-player.json");

    private MainWindow Open()
    {
        var store = new SessionStore(Path.Combine(_folder, "d"));
        if (!store.Exists) store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0" });
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), store);
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.UseAppLink(Path.Combine(_folder, "s"), Path.Combine(_folder, "d"), null);
        window.Show();
        return window;
    }

    private static async Task Until(Func<bool> done)
    {
        var end = DateTime.UtcNow.AddSeconds(20);
        while (!done())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(20);
        }
    }

    [AvaloniaFact]
    public async Task OffUntilTurnedOnThenALinkedAppCanPlayAFile()
    {
        var window = Open();
        Assert.False(window.Model.AppLinkOn);
        Assert.False(File.Exists(Presence));

        window.Model.AppLinkOn = true;
        Assert.True(File.Exists(Presence));
        using var file = JsonDocument.Parse(File.ReadAllText(Presence));
        var endpoint = file.RootElement.GetProperty("endpoint").GetString()!;

        var asking = LinkWire.Call(endpoint, "pair", new { app = "rt-audio-studio", name = "RT Audio Studio" }, TimeSpan.FromSeconds(20));
        await Until(() => window.LinkQuestion is not null);
        window.LinkQuestion!.Yes.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Until(() => asking.IsCompleted);
        var key = (await asking).GetProperty("key").GetString()!;

        var song = Path.Combine(_folder, "one.mp3");
        File.WriteAllBytes(song, []);
        var sending = LinkWire.Call(endpoint, "open_document", new { app = "rt-audio-studio", key, path = song }, TimeSpan.FromSeconds(20));
        await Until(() => sending.IsCompleted);
        await sending;
        Assert.Equal(["one.mp3"], window.Model.Queue.Items.Select(i => Path.GetFileName(i.Path)));

        window.Commands.Single(c => c.Name == "Recon Towers apps").Run();
        var apps = window.OpenApps!;
        await Until(() => apps.GetVisualDescendants().OfType<Button>()
            .Any(b => AutomationProperties.GetName(b) == "Unlink: RT Audio Studio"));
        Assert.All(apps.GetVisualDescendants().OfType<Button>().Where(b => b.TemplatedParent is null),
            b => Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(b))));

        window.Model.AppLinkOn = false;
        Assert.False(File.Exists(Presence));
        apps.Close();
        window.Close();
    }

    [AvaloniaFact]
    public void TheChoiceIsKeptAndClosingStopsListening()
    {
        var window = Open();
        window.Model.AppLinkOn = true;
        window.Close();
        Assert.False(File.Exists(Presence));

        var again = Open();
        Assert.True(again.Model.AppLinkOn);
        Assert.True(File.Exists(Presence));
        again.Model.AppLinkOn = false;
        again.Close();
    }
}
