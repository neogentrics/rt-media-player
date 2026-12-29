using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Theming;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ReconMediaPlayer.Core.Session;

using ReconMediaPlayer.App.ViewModels;

namespace ReconMediaPlayer.App.Views;

/// <summary>Something the player can be told to do, by name or by key.</summary>
/// <param name="Keys">The keys as shown to the person; empty when there are none.</param>
public sealed record PlayerCommand(string Name, string Keys, Action Run, Key Key = Key.None, KeyModifiers With = KeyModifiers.None)
{
    /// <summary>The name in the language in use. <see cref="Name"/> stays English: it is what the command is known by.</summary>
    public string Shown => Name.IndexOf(": ", StringComparison.Ordinal) is var at and > 0
        ? Words.T(Name[..at]) + ": " + Words.T(Name[(at + 2)..])
        : Words.T(Name);

    public string ShownKeys => Words.T(Keys);
}

// The keyboard, and the list of commands opened with Ctrl+K.
public partial class MainWindow
{
    private readonly DispatcherTimer _flash = new() { Interval = TimeSpan.FromSeconds(3) };
    private string _flashed = "";

    public IReadOnlyList<PlayerCommand> Commands { get; private set; } = [];

    private void SetUpKeys()
    {
        const KeyModifiers ctrl = KeyModifiers.Control;
        const KeyModifiers shift = KeyModifiers.Shift;
        Commands =
        [
            new("Play or pause", "Space", () => Model.PlayPauseCommand.Execute(null), Key.Space),
            new("Stop", "S", () => Model.StopCommand.Execute(null), Key.S),
            new("Next", "N", () => Model.NextCommand.Execute(null), Key.N),
            new("Previous", "P", () => Model.PreviousCommand.Execute(null), Key.P),
            new("Forward 5 seconds", "Right", () => Skip(5), Key.Right),
            new("Back 5 seconds", "Left", () => Skip(-5), Key.Left),
            new("Forward 30 seconds", "Ctrl+Right", () => Skip(30), Key.Right, ctrl),
            new("Back 30 seconds", "Ctrl+Left", () => Skip(-30), Key.Left, ctrl),
            new("Back 15 seconds", "J", () => Model.SkipBy(-15), Key.J),
            new("Skip ahead 30 seconds", "L", () => Model.SkipBy(30), Key.L),
            new("Add bookmark", "Ctrl+B", AddBookmark, Key.B, ctrl),
            new("Chapters and bookmarks", "C", ShowBook, Key.C),
            new("Treat this folder as a book", "", ToggleBook),
            .. Model.SleepChoices.Select((_, i) => new PlayerCommand(
                $"Sleep timer: {new[] { "No timer", "15 minutes", "30 minutes", "60 minutes", "End of chapter" }[i]}", "", () => Model.SleepIndex = i)),
            new("Show what's new", "", ShowWhatsNew),
            new("Show the Audio CD", "", () => ShowPage(LibraryPageKind.Discs)),
            new("Play audio CD", "", PlayDiscOrShow),
            new("Disc menu", "D", () => _engine.OpenDiscMenu(), Key.D),
            new("Eject the disc", "", EjectOrShow),
            new("Volume up", "Up", () => Louder(5), Key.Up),
            new("Volume down", "Down", () => Louder(-5), Key.Down),
            new("Mute or unmute", "M", () => Model.Muted = !Model.Muted, Key.M),
            new("Open the equaliser", "", ShowEqualiser),
            new("Open the visualiser", "", ShowVisualiser),
            new("Visualiser in the window", "", () => Model.VisualsOnStage = !Model.VisualsOnStage),
            new("Add a skin", "", () => _ = PickSkin(this)),
            new("Mini-player", "Ctrl+M", ToggleMiniPlayer, Key.M, ctrl),
            new("Plain window", "Esc in a skin", LeaveSkin),
            new("Measure the loudness of a folder", "", async () => await PickFolderToMeasure(this)),
            new("Stop measuring loudness", "", Model.StopMeasuring),
            new("Full screen", "F", ToggleFullScreen, Key.F),
            new("Faster", "]", () => ChangeSpeed(1), Key.OemCloseBrackets),
            new("Slower", "[", () => ChangeSpeed(-1), Key.OemOpenBrackets),
            new("Normal speed", "Backspace", () => Model.Speed = 1.0, Key.Back),
            new("Open file", "Ctrl+O", () => OpenFiles(this, new RoutedEventArgs()), Key.O, ctrl),
            new("Open folder", "Ctrl+Shift+O", () => OpenFolder(this, new RoutedEventArgs()), Key.O, ctrl | shift),
            new("Open web address", "Ctrl+L", () => Model.ShowAddressBoxCommand.Execute(null), Key.L, ctrl),
            new("Show or hide the playlist", "Q", () => Model.ShowQueue = !Model.ShowQueue, Key.Q),
            new("Add files to the playlist", "", () => AddFiles(this, new RoutedEventArgs())),
            new("Add a folder to the playlist", "", () => AddFolder(this, new RoutedEventArgs())),
            new("Save the playlist", "Ctrl+S", () => SaveQueue(this, new RoutedEventArgs()), Key.S, ctrl),
            new("Remove the selected entries from the playlist", "Delete in the playlist", RemoveSelected),
            new("Move the selected entries up", "Alt+Up in the playlist", () => MoveSelected(-1)),
            new("Move the selected entries down", "Alt+Down in the playlist", () => MoveSelected(1)),
            new("Clear the playlist", "", () => Model.ClearQueueCommand.Execute(null)),
            new("Shuffle on or off", "H", () => Flash(Words.T((Model.Shuffle = !Model.Shuffle) ? "Shuffle on" : "Shuffle off")), Key.H),
            new("Change repeat", "R", () => Flash(Model.RepeatChoices[Model.RepeatIndex = (Model.RepeatIndex + 1) % 3]), Key.R),
            new("Hardware video decoding on or off", "", () => Flash((Model.HardwareDecoding = !Model.HardwareDecoding)
                ? Words.T("Hardware video decoding on") : Words.T("Hardware video decoding off"))),
            new("Subtitles on or off", "V", ToggleSubtitles, Key.V),
            new("Next subtitle track", "Shift+V", () => NextTrack(subtitles: true), Key.V, shift),
            new("Next sound track", "B", () => NextTrack(subtitles: false), Key.B),
            new("Load subtitle file", "", () => _ = PickSubtitles()),
            new("Larger subtitles", "", () => Model.SubtitleSizeIndex = Math.Min(Model.SubtitleSizeIndex + 1, Model.SubtitleSizes.Count - 1)),
            new("Smaller subtitles", "", () => Model.SubtitleSizeIndex = Math.Max(Model.SubtitleSizeIndex - 1, 0)),
            new("Change subtitle colour", "", () => Flash(Words.T("Subtitles") + ": " + Model.SubtitleColours[Model.SubtitleColourIndex = (Model.SubtitleColourIndex + 1) % Model.SubtitleColours.Count])),
            new("Open the files on the other computer", "", () => Model.OpenThemCommand.Execute(null)),
            new("Leave the files on the other computer", "", () => Model.LeaveThemCommand.Execute(null)),
            new("Check for Updates…", "", () => _ = Model.LookForUpdate(asked: true)),
            new("Restart to update", "", RestartToUpdate),
            new("Help Center", "F1", ShowHelp, Key.F1),
            new("Tutorial", "", StartTutorial),
            new("About RT Media Player", "", ShowAbout),
            new("Show all commands", "Ctrl+K", ShowPalette, Key.K, ctrl),
            new("Preferences", "Ctrl+,", ShowSettings, Key.OemComma, ctrl),
            new("Recon Towers apps", "", ShowApps),
            .. Model.ThemeChoices.Select(t => new PlayerCommand($"Theme: {t.Label}", "", () => Model.SelectedTheme = t)),
            new PlayerCommand("Theme: Auto (follow the system)", "", () => Model.ThemeModeIndex = (int)ThemeMode.Auto),
            new PlayerCommand("Theme: Light", "", () => Model.ThemeModeIndex = (int)ThemeMode.Light),
            new PlayerCommand("Theme: Dark", "", () => Model.ThemeModeIndex = (int)ThemeMode.Dark),
            .. Model.LayoutChoices.Select((name, i) => new PlayerCommand($"Layout: {Enum.GetNames<PlayerLayout>()[i]}", "", () => Model.LayoutIndex = i)),
            .. Model.LookChoices.Select((name, i) => new PlayerCommand($"Look: {name}", "", () => Model.LookIndex = i)),
            .. Model.TypefaceChoices.Select((name, i) => new PlayerCommand($"Typeface: {name}", "", () => Model.TypefaceIndex = i)),
        ];

        _flash.Tick += (_, _) =>
        {
            _flash.Stop();
            if (Model.Message == _flashed) Model.Message = "";
        };
        PaletteSearch.TextChanged += (_, _) => FilterPalette();
        AddressBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) Model.OpenAddressCommand.Execute(null);
            else if (e.Key == Key.Escape) Model.CancelAddressCommand.Execute(null);
            else return;
            e.Handled = true;
        };
        PaletteList.Tapped += (_, e) =>
        {
            if ((e.Source as Control)?.DataContext is PlayerCommand command) RunFromPalette(command);
        };
        AddHandler(KeyDownEvent, OnShortcut, RoutingStrategies.Tunnel);
        // A button presses itself when Space comes up. When the player has used the Space that went
        // down, its coming up is used too, or the last button clicked would be pressed again.
        AddHandler(KeyUpEvent, (_, e) =>
        {
            if (e.Key != Key.Space || !_spaceTaken) return;
            _spaceTaken = false;
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        // A click anywhere else puts the list away.
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (Palette.IsVisible && e.Source is Visual v && v != Palette && !Palette.IsVisualAncestorOf(v)) HidePalette();
        }, RoutingStrategies.Tunnel);
    }

    private void OnShortcut(object? sender, KeyEventArgs e)
    {
        if (Palette.IsVisible)
        {
            OnPaletteKey(e);
            return;
        }
        // Keys inside an open panel or drop-down belong to it, and so do the menu bar's.
        if (e.Source is Visual source && (source.GetVisualRoot() != this || source == MainMenu || MainMenu.IsVisualAncestorOf(source))) return;
        if (MainMenu.IsOpen) return;

        // On a disc's menu the arrows and Enter are the disc's, as on a DVD player's remote control.
        if (_engine.DiscWaits && e.KeyModifiers == KeyModifiers.None && ForTheDisc(e.Source as Control))
        {
            if (e.Key is Key.Up or Key.Down or Key.Left or Key.Right)
                _engine.MoveInMenu(e.Key switch { Key.Up => MenuArrow.Up, Key.Down => MenuArrow.Down, Key.Left => MenuArrow.Left, _ => MenuArrow.Right });
            else if (e.Key == Key.Enter) _engine.PressMenu();
            if (e.Key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter)
            {
                e.Handled = true;
                return;
            }
        }

        var with = e.KeyModifiers;
        // On a Mac the Command key does what Ctrl does elsewhere.
        if (with.HasFlag(KeyModifiers.Meta) && OperatingSystem.IsMacOS()) with = (with & ~KeyModifiers.Meta) | KeyModifiers.Control;
        var command = Commands.FirstOrDefault(c => c.Key != Key.None && c.Key == e.Key && c.With == with);
        if (command is null || BelongsToControl(e.Source as Control, e.Key, with)) return;
        _spaceTaken = e.Key == Key.Space;
        command.Run();
        e.Handled = true;
    }

    private bool _spaceTaken;

    // Not where someone is typing, in a list, or moving about with Tab.
    private bool ForTheDisc(Control? focused) => focused is null || focused == Stage ||
        focused is not TextBox && !focused.Classes.Contains(":focus-visible") &&
        focused.FindAncestorOfType<ListBox>(includeSelf: true) is null;

    // Someone moving about with Tab expects Space and the arrows to work the thing they are on.
    // After a mouse click they mean the player.
    private static bool BelongsToControl(Control? focused, Key key, KeyModifiers with)
    {
        if (focused is null || with != KeyModifiers.None) return false;
        if (focused is TextBox) return true;
        var arrow = key is Key.Up or Key.Down or Key.Left or Key.Right;
        if (key is Key.Up or Key.Down && focused.FindAncestorOfType<ListBox>(includeSelf: true) is not null) return true;
        if (!focused.Classes.Contains(":focus-visible")) return false;
        if (key == Key.Space) return focused is Button or ListBoxItem or ComboBox;
        return arrow && focused is Slider or ComboBox or ListBox or ListBoxItem or Thumb;
    }

    private void Skip(int seconds)
    {
        if (Model.DurationSeconds <= 0) return;
        Model.PositionSeconds = Math.Clamp(Model.PositionSeconds + seconds, 0, Model.DurationSeconds);
    }

    private void Louder(int by)
    {
        Model.Muted = false; // a volume key is a wish to hear it
        Model.Volume = Math.Clamp(Model.Volume + by, 0, 100);
        Flash(Words.F("Volume {0}", Model.Volume.ToString("0")));
    }

    private void ChangeSpeed(int steps)
    {
        var index = Model.Speeds.ToList().IndexOf(Model.Speed) + steps;
        Model.Speed = Model.Speeds[Math.Clamp(index, 0, Model.Speeds.Count - 1)];
        Flash(Words.F("Speed {0}", $"{Model.Speed}×"));
    }

    private void ToggleSubtitles()
    {
        if (Model.HasTranscript)
        {
            Flash(Words.T(Model.ToggleTranscript() ? "Subtitles on" : "Subtitles off"));
            return;
        }
        Model.RefreshTracks();
        if (Model.SubtitleTracks.Count == 0)
        {
            Flash(Words.T("No subtitles for this file."));
            return;
        }
        var off = Model.SelectedSubtitle is null or { Id: -1 };
        Model.SelectedSubtitle = Model.SubtitleTracks[off ? 1 : 0];
        Flash(Words.T(off ? "Subtitles on" : "Subtitles off"));
    }

    private void NextTrack(bool subtitles)
    {
        Model.RefreshTracks();
        var tracks = subtitles ? Model.SubtitleTracks : Model.SoundTracks;
        if (tracks.Count == 0) return;
        var current = subtitles ? Model.SelectedSubtitle : Model.SelectedSound;
        var next = tracks[(tracks.ToList().IndexOf(current!) + 1) % tracks.Count];
        if (subtitles) Model.SelectedSubtitle = next;
        else Model.SelectedSound = next;
        Flash($"{Words.T(subtitles ? "Subtitles" : "Sound")}: {next.Name}");
    }

    // A short note for a change that might not show.
    private void Flash(string text)
    {
        Model.Message = _flashed = text;
        _flash.Stop();
        _flash.Start();
    }

    public bool IsPaletteOpen => Palette.IsVisible;

    private void ShowPalette()
    {
        Palette.IsVisible = true;
        PaletteSearch.Text = "";
        FilterPalette();
        PaletteSearch.Focus();
    }

    private void HidePalette()
    {
        Palette.IsVisible = false;
        Stage.Focus();
    }

    private void FilterPalette()
    {
        var words = (PaletteSearch.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        PaletteList.ItemsSource = Commands
            .Where(c => words.All(w => c.Shown.Contains(w, StringComparison.OrdinalIgnoreCase)
                || c.Name.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        PaletteList.SelectedIndex = 0;
    }

    private void OnPaletteKey(KeyEventArgs e)
    {
        var count = PaletteList.ItemCount;
        if (e.Key == Key.Escape) HidePalette();
        else if (e.Key == Key.Enter && PaletteList.SelectedItem is PlayerCommand command) RunFromPalette(command);
        else if (e.Key is Key.Down or Key.Up && count > 0)
        {
            PaletteList.SelectedIndex = (PaletteList.SelectedIndex + (e.Key == Key.Down ? 1 : count - 1)) % count;
            PaletteList.ScrollIntoView(PaletteList.SelectedIndex);
        }
        else return; // typing goes to the search box
        e.Handled = true;
    }

    private void RunFromPalette(PlayerCommand command)
    {
        HidePalette();
        command.Run();
    }
}
