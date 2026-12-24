using Avalonia.Threading;
using ReconMediaPlayer.Core.Help;

namespace ReconMediaPlayer.App.Views;

// What's new: once after an update, and whenever asked for.
public partial class MainWindow
{
    private WhatsNewWindow? _whatsNewWindow;

    public WhatsNewWindow? OpenWhatsNew => _whatsNewWindow;

    /// <param name="fresh">The app had no settings yet: a first run, not an update.</param>
    private void SetUpWhatsNew(bool fresh)
    {
        if (_store is null) return;
        Opened += (_, _) =>
        {
            // Not over the question a first run asks; it comes once that has been answered.
            if (!fresh && Tutorial.ShouldOffer(_settings)) return;
            var due = WhatsNew.Due(Changelog(), AppInfo.Version, _settings.SeenVersion, fresh);
            if (due.Remember is { } version) _settings.SeenVersion = version;
            // After the window is up, so it has something to sit on.
            if (due.Entries is { } entries) Dispatcher.UIThread.Post(() => ShowWhatsNew(entries));
        };
    }

    /// <summary>From Help or About: this version's notes.</summary>
    private void ShowWhatsNew() =>
        ShowWhatsNew(WhatsNew.Due(Changelog(), AppInfo.Version, "", fresh: false, onStart: false).Entries ?? []);

    private void ShowWhatsNew(IReadOnlyList<ReleaseEntry> entries)
    {
        if (_whatsNewWindow is not null)
        {
            _whatsNewWindow.Activate();
            return;
        }

        var window = _whatsNewWindow = new WhatsNewWindow(entries, AppInfo.Version, Brush(Skin.Accent), Brush(Skin.OnAccent));
        window.Closed += (_, _) => _whatsNewWindow = null;
        DressWindow(window, Skin);
        TakeKeys(window);
        window.Show(this);
    }

    // The changelog travels inside the app.
    private static string Changelog()
    {
        using var stream = typeof(AppInfo).Assembly.GetManifestResourceStream("CHANGELOG.md");
        if (stream is null) return "";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
