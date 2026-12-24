using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Help;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App.Tests;

public sealed class WhatsNewWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-new-").FullName;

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

    private static void Press(Window window, string name)
    {
        window.FindControl<Button>(name)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void AFirstRunShowsNothingAndRemembersTheVersion()
    {
        var window = Open();

        Assert.Null(window.OpenWhatsNew);
        Close(window);
        Assert.Equal(AppInfo.Version, Store.Load().SeenVersion);
    }

    [AvaloniaFact]
    public void AnUpdateShowsItOnce()
    {
        // As 1.7.0 left things: settings, and no version seen.
        Store.Save(new Settings { TutorialSkipped = true });

        var window = Open();

        var news = Assert.IsType<WhatsNewWindow>(window.OpenWhatsNew);
        // The release's own notes must have the short list the window leads with.
        var entry = Assert.Single(WhatsNew.Since(File.ReadAllText(Changelog()), "", AppInfo.Version));
        Assert.NotEmpty(entry.Points);
        Assert.Contains(entry.Points[0].Text, news.Shown);
        var brief = news.Shown;
        Press(news, "MoreButton");
        Assert.True(news.Shown.Length > brief.Length);
        Press(news, "CloseButton");
        Assert.Null(window.OpenWhatsNew);
        Close(window);

        window = Open();
        Assert.Null(window.OpenWhatsNew);
        Close(window);
    }

    [AvaloniaFact]
    public void ItCanBeAskedForAtAnyTime()
    {
        var window = Open();

        window.Commands.Single(c => c.Name == "Show what's new").Run();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(AppInfo.Version, window.OpenWhatsNew!.Shown);
        window.OpenWhatsNew.Close();
        Close(window);
    }

    private static string Changelog()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "CHANGELOG.md"))) folder = folder.Parent!;
        return Path.Combine(folder.FullName, "CHANGELOG.md");
    }
}
