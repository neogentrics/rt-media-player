using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Skins;

namespace ReconMediaPlayer.App.Views;

// Skins: the plain window steps aside for a drawn one, and comes back with Esc.
public partial class MainWindow
{
    public const string MiniPlayer = "stock:mini";

    private SkinWindow? _skinWindow;
    private SkinShelf _skins = null!;
    private bool _skinsReady;
    private bool _closingSkin;
    private string _beforeMini = "";
    private PixelPoint? _skinPlace;

    public SkinWindow? OpenSkin => _skinWindow;

    // The things a key can do without the plain window; anything else brings it back first.
    private static readonly HashSet<string> WorksInSkin =
    [
        "Play or pause", "Stop", "Next", "Previous", "Forward 5 seconds", "Back 5 seconds", "Forward 30 seconds",
        "Back 30 seconds", "Back 15 seconds", "Skip ahead 30 seconds", "Volume up", "Volume down", "Mute or unmute",
        "Faster", "Slower", "Normal speed", "Subtitles on or off", "Next subtitle track", "Next sound track",
        "Open the equaliser", "Open the visualiser"
    ];

    private void SetUpSkins(string? data)
    {
        _skins = new SkinShelf(data,
        [
            Stock("modern", "Modern"),
            Stock("classic", "Classic"),
            Stock("mini", "Mini-player")
        ]);
        ListSkins();

        static (string, string, Func<Stream>) Stock(string file, string name) => ($"stock:{file}", name,
            () => typeof(MainWindow).Assembly.GetManifestResourceStream($"skins/{file}.reconskin")!);
    }

    private void ListSkins() => Model.SkinChoices =
        [("", Words.T("None (the plain window)")), .. _skins.All().Select(s => (s.Id, s.Id.StartsWith("stock:", StringComparison.Ordinal) ? Words.T(s.Name) : s.Name))];

    // At start the skin waits for anything that wants the plain window first.
    private void ShowSkinAtStart()
    {
        if (_whatsNewWindow is { } news) news.Closed += (_, _) => ShowSkinAtStart();
        else if (!IsTutorialShowing)
        {
            _skinsReady = true;
            ApplySkin();
        }
        else _skinsReady = true;
    }

    private void ApplySkin()
    {
        if (!_skinsReady) return;
        var id = Model.SkinChoice;
        if (id.Length == 0)
        {
            ShowPlain();
            return;
        }
        ReconSkin skin;
        try
        {
            skin = _skins.Load(id);
        }
        catch (SkinException e)
        {
            // A bad skin never keeps the player from opening.
            ShowPlain();
            Model.SkinChoice = "";
            Model.Message = e.Message;
            return;
        }
        if (IsFullScreen) ToggleFullScreen();
        _settingsWindow?.Close();
        _equaliserWindow?.Close();
        _visualiserWindow?.Close();
        if (_skinWindow is not null)
        {
            Show(); // never a moment with no window at all
            CloseSkinWindow();
        }
        var colours = new SkinColours(Solid(Skin.Accent), Solid(Skin.OnAccent), Solid(Skin.Page), Solid(Skin.Text), Solid(Skin.Text, 0.65));
        var window = _skinWindow = new SkinWindow(skin, Model, _engine, colours,
            name => this.TryFindResource(name, out var found) ? found as Geometry : null, SkinDoes, _visuals);
        window.Icon = Icon;
        DressWindow(window, Skin);
        window.Background = Brushes.Transparent;
        window.KeyDown += OnSkinKey;
        // Files dropped on a skin play, as on the plain window.
        DragDrop.SetAllowDrop(window, true);
        window.AddHandler(DragDrop.DropEvent, OnDrop);
        window.AddHandler(DragDrop.DragOverEvent, (_, e) =>
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None);
        window.Closing += (_, e) =>
        {
            // The system closing everything is not held up: the plain window asks its own questions.
            if (_closingSkin || e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown) return;
            // Closing a skin closes the player, by way of the plain window and its questions.
            e.Cancel = true;
            Dispatcher.UIThread.Post(() => SkinDoes("close"));
        };
        window.Closed += (_, _) =>
        {
            if (_skinWindow == window) _skinWindow = null;
        };
        if (_skinPlace is { } place)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = place;
        }
        else window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        window.Show();
        Hide();

        Color Solid(Core.Theming.Rgba colour, double share = 1)
        {
            var brush = (ISolidColorBrush)Brush(colour);
            return new Color((byte)(255 * share), brush.Color.R, brush.Color.G, brush.Color.B);
        }
    }

    private void CloseSkinWindow()
    {
        if (_skinWindow is not { } window) return;
        _skinPlace = window.Position;
        _skinWindow = null;
        _closingSkin = true;
        _equaliserWindow?.Close();
        _visualiserWindow?.Close();
        window.Close();
        _closingSkin = false;
    }

    /// <summary>Brings the plain window back. The chosen skin is the caller's to keep or drop.</summary>
    private void ShowPlain()
    {
        if (_skinWindow is null) return;
        Show();
        CloseSkinWindow();
        Activate();
    }

    /// <summary>Leaves the skin for good: the choice goes back to the plain window.</summary>
    public void LeaveSkin()
    {
        Model.SkinChoice = "";
        ShowPlain();
    }

    public void ToggleMiniPlayer()
    {
        if (Model.SkinChoice == MiniPlayer) Model.SkinChoice = _beforeMini;
        else
        {
            _beforeMini = Model.SkinChoice;
            Model.SkinChoice = MiniPlayer;
        }
    }

    private async void SkinDoes(string what)
    {
        switch (what)
        {
            case "plain":
                LeaveSkin();
                break;
            case "minimize":
                if (_skinWindow is not null) _skinWindow.WindowState = WindowState.Minimized;
                break;
            case "close":
                // The choice stays, so the player comes back the way it was left.
                ShowPlain();
                Close();
                break;
            case "equaliser":
                ShowEqualiser();
                break;
            case "open":
                if (_skinWindow is { } window) OpenItems(await window.StorageProvider.OpenFilePickerAsync(
                    new FilePickerOpenOptions { Title = Words.T("Open"), AllowMultiple = true }));
                break;
        }
    }

    private void OnSkinKey(object? sender, KeyEventArgs e)
    {
        var with = e.KeyModifiers;
        if (with.HasFlag(KeyModifiers.Meta) && OperatingSystem.IsMacOS()) with = (with & ~KeyModifiers.Meta) | KeyModifiers.Control;
        if (e.Key == Key.Escape && with == KeyModifiers.None)
        {
            e.Handled = true;
            LeaveSkin();
            return;
        }
        var command = Commands.FirstOrDefault(c => c.Key != Key.None && c.Key == e.Key && c.With == with);
        if (command is null || BelongsToControl(e.Source as Control, e.Key, with)) return;
        e.Handled = true;
        // Full screen, settings and the rest need the plain window: it comes back for this run.
        if (!WorksInSkin.Contains(command.Name) && command.Name != "Mini-player") ShowPlain();
        command.Run();
    }

    private void SkinFollows(string? changed)
    {
        switch (changed)
        {
            // Not at once: the change may come from a list in a window that is about to close.
            case nameof(MainViewModel.SkinChoice):
                Dispatcher.UIThread.Post(ApplySkin);
                break;
            // A question has to be seen; the skin is back at the next start.
            case nameof(MainViewModel.Question) when Model.Question.Length > 0:
                ShowPlain();
                break;
            case nameof(MainViewModel.SelectedTheme) or nameof(MainViewModel.ThemeModeIndex) or nameof(MainViewModel.LanguageSetting) or nameof(MainViewModel.LookIndex):
                if (changed == nameof(MainViewModel.LanguageSetting)) ListSkins();
                if (_skinWindow is not null) Dispatcher.UIThread.Post(ApplySkin);
                break;
        }
    }

    /// <summary>Checks a skin file, keeps a copy and puts it on.</summary>
    public void AddSkin(string path)
    {
        try
        {
            var id = _skins.Add(path);
            ListSkins();
            // The same name again is a new version of it.
            if (Model.SkinChoice == id) ApplySkin();
            else Model.SkinChoice = id;
        }
        catch (SkinException e)
        {
            Model.Message = e.Message;
            Flash(e.Message);
        }
    }

    public void RemoveSkin()
    {
        var id = Model.SkinChoice;
        if (!SkinShelf.IsAdded(id)) return;
        Model.SkinChoice = "";
        _skins.Remove(id);
        ListSkins();
    }

    private async Task PickSkin(Window owner)
    {
        var picked = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Words.T("Add a skin"),
            FileTypeFilter = [new FilePickerFileType(Words.T("Skins")) { Patterns = ["*" + ReconSkin.Extension] }]
        });
        if (LocalPaths(picked).FirstOrDefault() is { } path) AddSkin(path);
    }
}
