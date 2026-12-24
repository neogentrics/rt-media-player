using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Suite.Link;

namespace ReconMediaPlayer.App.Views;

/// <summary>Where one Recon app stands with this one.</summary>
public enum AppState
{
    Linked,
    Found,
    Installed,
    Missing
}

/// <summary>One row of the Apps panel.</summary>
public sealed record AppRow(string Id, string Name, string About, string? Page, string? Launch, AppState State,
    bool Running, bool NeedsUpdate, string Line);

/// <summary>App Link: the choice, the question another app raises, the status icon and the Apps panel.</summary>
public partial class MainWindow
{
    private AppLink? _link;
    private string _linkFolder = "";
    private AppsWindow? _appsWindow;
    private IReadOnlyList<AppRow> _apps = [];

    public AppsWindow? OpenApps => _appsWindow;

    /// <summary>The link question on screen, if one is.</summary>
    public LinkQuestionWindow? LinkQuestion { get; private set; }

    /// <summary>
    /// Makes linking possible for this window. It listens only while the person has it turned on.
    /// </summary>
    public void UseAppLink(string linkFolder, string dataFolder, IKeySafe? safe)
    {
        _linkFolder = linkFolder;
        _link = new AppLink(linkFolder, dataFolder, AppInfo.Version, new LinkStore(dataFolder, safe),
            AskToLink, PlaySent, LinkStatusNow);
        Model.CanAppLink = true;
        AppsButton.IsVisible = true;
        AppsButton.Click += (_, _) => ShowApps();
        Model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.AppLinkOn)) ApplyAppLink();
        };
        Closed += (_, _) => _link.Stop();
        ApplyAppLink();
    }

    private void ApplyAppLink()
    {
        if (_link is null) return;
        if (!Model.AppLinkOn) _link.Stop();
        else if (!_link.Start())
        {
            Model.AppLinkOn = false;
            Flash(Words.T("App Link couldn’t start."));
            return;
        }
        _ = LookForApps();
    }

    /// <summary>Looks once: at the start, when the panel opens, and on Refresh.</summary>
    public async Task LookForApps()
    {
        if (_link is null) return;
        var link = _link;
        var on = link.Running;
        // Away from the window: the system's safe can take a while, and so can a silent app.
        var (rows, lasting) = await Task.Run(async () => await Rows(link, _linkFolder, on));
        if (on != link.Running) return; // turned on or off meanwhile: that look is on its way
        _apps = rows;
        PaintAppsDot();
        _appsWindow?.Fill(rows, on, lasting);
    }

    private static async Task<(IReadOnlyList<AppRow>, bool)> Rows(AppLink link, string folder, bool on)
    {
        var found = on ? await link.Found() : [];
        var links = on ? link.Links.All() : new Dictionary<string, Link>();
        var known = SuiteApps.All.Select(a => a.Id).ToList();
        // Any app may ask to link, so one that is not on the list still shows, and can be unlinked.
        var others = links.Keys.Concat(found.Select(f => f.Id)).Except(known);
        var rows = new List<AppRow>();
        foreach (var id in known.Concat(others))
        {
            var suite = SuiteApps.All.FirstOrDefault(a => a.Id == id);
            var running = found.FirstOrDefault(f => f.Id == id);
            var linked = links.TryGetValue(id, out var saved);
            var launch = SuiteApps.Installed(folder, id);
            var state = linked ? AppState.Linked : running is not null ? AppState.Found
                : launch is not null ? AppState.Installed : AppState.Missing;
            var line = linked && running is not null ? await link.LineOf(running) : "";
            rows.Add(new AppRow(id, suite?.Name ?? saved?.Name ?? running?.Name ?? id, suite?.About ?? "", suite?.Page, launch,
                state, running is not null, running is { MinProtocol: > LinkWire.Protocol }, line));
        }
        return (rows, !on || link.Links.Lasting);
    }

    // The dot only sums up; the panel says it in words.
    private void PaintAppsDot()
    {
        var colour = _link is not { Running: true } ? null
            : _apps.Any(a => a.State == AppState.Linked) ? "#3DBB6A"
            : _apps.Any(a => a.State != AppState.Missing) ? "#E5A50A"
            : "#8A8F98";
        AppsDot.Fill = colour is null ? Brushes.Transparent : new SolidColorBrush(Color.Parse(colour));
    }

    private void ShowApps()
    {
        if (_link is null) return;
        if (_appsWindow is not null)
        {
            _appsWindow.Activate();
            return;
        }
        var window = _appsWindow = new AppsWindow(AppAction, () => _ = LookForApps(), () => Model.AppLinkOn = true);
        window.Closed += (_, _) => _appsWindow = null;
        DressWindow(window, Skin);
        TakeKeys(window);
        window.Fill(_apps, _link.Running, true);
        window.Show(this);
        _ = LookForApps();
    }

    private async Task AppAction(AppRow app, string action)
    {
        if (_link is null) return;
        try
        {
            switch (action)
            {
                case AppsWindow.Get when app.Page is not null:
                    await Launcher.LaunchUriAsync(new Uri(app.Page));
                    return;
                case AppsWindow.OpenIt:
                    if (app.Launch is null || !SuiteApps.Open(app.Launch)) _appsWindow?.Say(Words.T("That didn’t work."));
                    return;
                case AppsWindow.LinkIt:
                    _appsWindow?.Say(Words.F("Answer in {0}", app.Name));
                    await _link.PairWith(app.Id);
                    break;
                case AppsWindow.UnlinkIt:
                    await _link.Unlink(app.Id);
                    break;
            }
            _appsWindow?.Say("");
            await LookForApps();
        }
        catch (LinkException e)
        {
            // The other app's own words, already cleaned.
            _appsWindow?.Say(e.Message);
        }
    }

    // ---- what a linked app asks for

    private Task<bool> AskToLink(string name, CancellationToken gone) => Dispatcher.UIThread.InvokeAsync(async () =>
    {
        BringForward();
        var window = LinkQuestion = new LinkQuestionWindow(name);
        DressWindow(window, Skin);
        using var stop = gone.Register(() => Dispatcher.UIThread.Post(window.Close));
        window.Show(_skinWindow as Window ?? this);
        var yes = await window.Answer;
        LinkQuestion = null;
        _ = Dispatcher.UIThread.InvokeAsync(async () =>
        {
            await Task.Delay(300); // the key is saved just after the answer
            await LookForApps();
        });
        return yes;
    });

    private Task PlaySent(string path) => Dispatcher.UIThread.InvokeAsync(() => Given([path])).GetTask();

    private Task<LinkStatus> LinkStatusNow() => Dispatcher.UIThread.InvokeAsync(() =>
    {
        // Only a file's name: not where it is, and nothing of a web address.
        var path = _engine.Path;
        var state = _engine.State;
        if (path is null || path.Contains("://") || state is not (PlayerState.Playing or PlayerState.Paused))
            return new LinkStatus("idle", "");
        var words = state == PlayerState.Playing ? "Playing: “{0}”" : "Open: “{0}”";
        return new LinkStatus("open", Words.F(words, Path.GetFileName(path)));
    }).GetTask();
}
