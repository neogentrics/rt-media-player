using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App.Tests;

public sealed class GivenFilesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-given-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Song(string name)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, []);
        return path;
    }

    [AvaloniaFact]
    public void FilesArrivingTogetherAllEndUpInTheQueue()
    {
        var store = new SessionStore(Path.Combine(_folder, "data"));
        store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0" });
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), store);
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.Show();

        // As when three files are chosen together and each starts a copy.
        window.Given([Song("one.mp3")]);
        window.Given([Song("two.mp3")]);
        window.Given([]);
        window.Given([Song("three.mp3")]);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["one.mp3", "two.mp3", "three.mp3"],
            window.Model.Queue.Items.Select(i => Path.GetFileName(i.Path)));
        window.Close();
    }
}
