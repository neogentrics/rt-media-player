using Avalonia.Controls;
using Avalonia.Input;

namespace ReconMediaPlayer.App.Views;

// The menu bar. Most of it is the same commands the keyboard and Ctrl+K use, so they can't drift
// apart. Each menu is filled again as it opens, so its ticks and tracks are today's.
public partial class MainWindow
{
    private SettingsWindow? _settingsWindow;

    private void SetUpMenus()
    {
        Fill(FileMenu, () =>
        [
            Run("_Open file…", "Open file"),
            Run("Open _folder…", "Open folder"),
            Run("Open _web address…", "Open web address"),
            // Only where there is a drive, or a disc has been seen.
            .. Model.Discs.Available ? new Control[] { Run("Play audio C_D", "Play audio CD") } : [],
            .. Model.Discs.HasDrive ? new Control[] { Run("E_ject the disc", "Eject the disc") } : [],
            .. _engine.OnDiscWithMenus ? new Control[] { Run("Disc _menu", "Disc menu") } : [],
            new Separator(),
            Run("_Add files to the playlist…", "Add files to the playlist"),
            Run("Add a folder to the playlist…", "Add a folder to the playlist"),
            Run("_Save the playlist…", "Save the playlist"),
            Run("_Clear the playlist", "Clear the playlist"),
            new Separator(),
            Run("_Load subtitle file…", "Load subtitle file"),
            new Separator(),
            Item("E_xit", Close)
        ]);
        Fill(PlayMenu, PlayItems);
        Fill(ViewMenu, () =>
        [
            Tick("_Playlist", Model.ShowQueue, () => Model.ShowQueue = !Model.ShowQueue, "Show or hide the playlist"),
            Run("_Full screen", "Full screen"),
            new Separator(),
            Choices("L_ayout", Model.LayoutChoices, Model.LayoutIndex, i => Model.LayoutIndex = i),
            Choices("_Theme", Model.ThemeChoices.Select(t => t.Label), Model.ThemeChoices.ToList().IndexOf(Model.SelectedTheme),
                i => Model.SelectedTheme = Model.ThemeChoices[i]),
            Choices("Light or _dark", Model.ThemeModes, Model.ThemeModeIndex, i => Model.ThemeModeIndex = i),
            Choices("_Look", Model.ShownLooks, Model.ShownLookIndex, i => Model.ShownLookIndex = i),
            .. Model.CanBeBlue ? new Control[] { Tick("_Blue version", Model.BlueVersion, () => Model.BlueVersion = !Model.BlueVersion) } : [],
            Choices("Typefa_ce", Model.TypefaceChoices, Model.TypefaceIndex, i => Model.TypefaceIndex = i),
            Tick("Visualiser in the _window", Model.VisualsOnStage, () => Model.VisualsOnStage = !Model.VisualsOnStage,
                "Visualiser in the window"),
            Choices("Visualiser st_yle", Model.VisualStyles, Model.VisualStyleIndex, i => Model.VisualStyleIndex = i),
            Choices("Visualiser c_olours", Model.VisualColourChoices, Model.VisualColourIndex, i => Model.VisualColourIndex = i),
            Run("Visuali_ser…", "Open the visualiser"),
            new Separator(),
            Choices("S_kin", Model.SkinNames, Model.SkinIndex, i => Model.SkinIndex = i),
            Run("_Add a skin…", "Add a skin"),
            Tick("Min_i-player", Model.SkinChoice == MiniPlayer, ToggleMiniPlayer, "Mini-player")
        ]);
        Fill(ToolsMenu, () =>
        [
            Tick("_Hardware video decoding", Model.HardwareDecoding, () => Model.HardwareDecoding = !Model.HardwareDecoding,
                "Hardware video decoding on or off"),
            .. _link is null ? [] : new Control[] { Run("Recon Towers _apps…", "Recon Towers apps") },
            Run("All _commands…", "Show all commands"),
            Run("_Preferences…", "Preferences")
        ]);
        Fill(HelpMenu, () =>
        {
            // In the suite's order: Help Center, Tutorial, Check for Updates…, About.
            var items = new List<Control>
            {
                Run("_Help Center", "Help Center"),
                Run("_Tutorial", "Tutorial"),
                Run("Check for _Updates…", "Check for Updates…")
            };
            if (Model.ReadyVersion is not null) items.Add(Item(Model.RestartText, RestartToUpdate));
            items.Add(Run("What's _new", "Show what's new"));
            items.Add(Item(Words.F("_About {0}", $"{AppInfo.Name} {AppInfo.Version}".TrimEnd()), ShowAbout));
            return items;
        });

        // The same things where the playlist is.
        var list = new ContextMenu();
        list.Opening += (_, _) => list.ItemsSource = new Control[]
        {
            Item("Play", () => { if (QueueList.SelectedItem is Core.Queue.QueueItem item) Model.PlayChosen(item); }),
            Run("Move up", "Move the selected entries up"),
            Run("Move down", "Move the selected entries down"),
            Run("Remove", "Remove the selected entries from the playlist"),
            new Separator(),
            Run("Add files…", "Add files to the playlist"),
            Run("Add a folder…", "Add a folder to the playlist"),
            Run("Clear the playlist", "Clear the playlist")
        };
        QueueList.ContextMenu = list;
    }

    private List<Control> PlayItems()
    {
        var items = new List<Control>
        {
            Run(Model.IsPlaying ? "_Pause" : "_Play", "Play or pause"),
            Run("_Stop", "Stop"),
            Run("P_revious", "Previous"),
            Run("_Next", "Next"),
            new Separator(),
            Run("_Forward 5 seconds", "Forward 5 seconds"),
            Run("_Back 5 seconds", "Back 5 seconds"),
            new Separator(),
            Tick("S_huffle", Model.Shuffle, () => Model.Shuffle = !Model.Shuffle, "Shuffle on or off"),
            Choices("Rep_eat", Model.RepeatChoices, Model.RepeatIndex, i => Model.RepeatIndex = i),
            Choices("Spee_d", Model.Speeds.Select(s => $"{s}×"), Model.Speeds.ToList().IndexOf(Model.Speed),
                i => Model.Speed = Model.Speeds[i]),
            Tick("_Mute", Model.Muted, () => Model.Muted = !Model.Muted, "Mute or unmute"),
            new Separator(),
            Run("E_qualiser…", "Open the equaliser"),
            Model.IsMeasuring
                ? Run("Stop measuring _loudness", "Stop measuring loudness")
                : Run("Measure _loudness of a folder…", "Measure the loudness of a folder")
        };
        Model.RefreshTracks();
        // Only where there is something to choose.
        if (Model.SoundTracks.Count > 0 || Model.SubtitleTracks.Count > 0) items.Add(new Separator());
        if (Model.SoundTracks.Count > 0)
        {
            var sound = Model.SoundTracks;
            items.Add(Choices("Sound _track", sound.Select(t => t.Name), sound.ToList().IndexOf(Model.SelectedSound!),
                i => Model.SelectedSound = sound[i]));
        }
        if (Model.SubtitleTracks.Count > 0)
        {
            var subtitles = Model.SubtitleTracks;
            items.Add(Choices("S_ubtitles", subtitles.Select(t => t.Name), subtitles.ToList().IndexOf(Model.SelectedSubtitle!),
                i => Model.SelectedSubtitle = subtitles[i]));
        }
        items.AddRange(BookItems());
        return items;
    }

    private static void Fill(MenuItem menu, Func<IEnumerable<Control>> items)
    {
        menu.ItemsSource = items().ToList();
        menu.SubmenuOpened += (_, e) =>
        {
            if (e.Source == menu) menu.ItemsSource = items().ToList();
        };
    }

    private static MenuItem Item(string header, Action run)
    {
        var item = new MenuItem { Header = Words.T(header) };
        item.Click += (_, _) => run();
        return item;
    }

    // A command by its name, showing its key.
    private MenuItem Run(string header, string command)
    {
        var known = Commands.Single(c => c.Name == command);
        var item = Item(header, known.Run);
        if (known.Key != Key.None) item.InputGesture = new KeyGesture(known.Key, known.With);
        return item;
    }

    private MenuItem Tick(string header, bool on, Action toggle, string? command = null)
    {
        var item = Item(header, toggle);
        item.ToggleType = MenuItemToggleType.CheckBox;
        item.IsChecked = on;
        var known = Commands.FirstOrDefault(c => c.Name == command);
        if (known is { Key: not Key.None }) item.InputGesture = new KeyGesture(known.Key, known.With);
        return item;
    }

    private static MenuItem Choices(string header, IEnumerable<string> names, int chosen, Action<int> choose) => new()
    {
        Header = Words.T(header),
        ItemsSource = names.Select((name, i) =>
        {
            var item = Item(name, () => choose(i));
            item.ToggleType = MenuItemToggleType.Radio;
            item.IsChecked = i == chosen;
            return item;
        }).ToList()
    };

    public SettingsWindow? OpenSettings => _settingsWindow;

    private ThemeWindow? _themeWindow;

    public ThemeWindow? OpenTheme => _themeWindow;

    public void ShowTheme()
    {
        if (_themeWindow is not null)
        {
            _themeWindow.Activate();
            return;
        }
        var window = _themeWindow = new ThemeWindow(Model);
        window.Closed += (_, _) => _themeWindow = null;
        DressWindow(window, Skin);
        TakeKeys(window);
        PopupFit.Follow(window, this);
        window.Show(this);
    }

    private void ShowSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }
        var window = _settingsWindow = new SettingsWindow(Model, RestartToUpdate, ShowTheme, () => PickLibraryFolder(_settingsWindow!),
            ShowEqualiser, () => PickFolderToMeasure(_settingsWindow!), ShowVisualiser,
            () => PickSkin(_settingsWindow!), RemoveSkin, ShowApps);
        window.Closed += (_, _) => _settingsWindow = null;
        DressWindow(window, Skin);
        TakeKeys(window);
        PopupFit.Follow(window, this);
        window.Show(this);
    }
}
