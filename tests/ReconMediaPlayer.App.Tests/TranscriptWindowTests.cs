using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App.Tests;

public sealed class TranscriptWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-words-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    // Ten seconds of silence.
    private string Recording()
    {
        const int rate = 8000, bytes = rate * 2 * 10;
        var path = Path.Combine(_folder, "talk.wav");
        using var file = new BinaryWriter(File.Create(path));
        file.Write("RIFF"u8);
        file.Write(36 + bytes);
        file.Write("WAVEfmt "u8);
        file.Write(16);
        file.Write((short)1);
        file.Write((short)1);
        file.Write(rate);
        file.Write(rate * 2);
        file.Write((short)2);
        file.Write((short)16);
        file.Write("data"u8);
        file.Write(bytes);
        file.Write(new byte[bytes]);
        return path;
    }

    [AvaloniaFact]
    public async Task ATranscriptBesideARecordingIsShownAsItPlays()
    {
        var path = Recording();
        File.WriteAllText(Path.Combine(_folder, "talk.srt"), "1\n00:00:00,000 --> 00:00:09,000\nThe words being said\n");
        var store = new SessionStore(Path.Combine(_folder, "data"));
        store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0" });
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), store);
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.Show();

        window.Model.Open([path]);
        var end = DateTime.UtcNow.AddSeconds(20);
        while (window.Model.SpokenLine.Length == 0)
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(20);
        }
        Assert.Equal("The words being said", window.FindControl<TextBlock>("SpokenText")!.Text);

        window.Commands.Single(c => c.Name == "Subtitles on or off").Run();
        Assert.Equal("", window.Model.SpokenLine);
        window.Commands.Single(c => c.Name == "Subtitles on or off").Run();
        Assert.Equal("The words being said", window.Model.SpokenLine);
        window.Close();
    }

    [AvaloniaFact]
    public async Task TheVisualiserPlaysInTheMainWindowWhileSoundPlays()
    {
        var path = Recording();
        var store = new SessionStore(Path.Combine(_folder, "data"));
        store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0", CalmVisuals = false });
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), store);
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.Show();
        Assert.Null(window.StageView);

        window.Model.Open([path]);
        var end = DateTime.UtcNow.AddSeconds(20);
        while (window.StageView is null)
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(20);
        }

        window.Model.CalmVisuals = true;
        Assert.Null(window.StageView);
        window.Model.CalmVisuals = false;
        Assert.NotNull(window.StageView);

        window.Commands.Single(c => c.Name == "Visualiser in the window").Run();
        Assert.Null(window.StageView);
        window.Close();
        Assert.False(store.Load().VisualsOnStage);
    }
}
