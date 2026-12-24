using Avalonia;
using Avalonia.Input;
using System.Text.RegularExpressions;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.App.Tests;

/// <summary>
/// Access: a name on everything that can be pressed, every word in the table, the keyboard
/// reaching everything, and the player saying itself in the other languages.
/// </summary>
public sealed class AccessTests
{
    private static MainWindow Open()
    {
        var window = new MainWindow(new PlayerEngine("--aout=dummy"));
        window.Show();
        return window;
    }

    private static string SourceFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "ReconMediaPlayer.sln"))) folder = folder.Parent;
        return Path.Combine(folder!.FullName, "src", "ReconMediaPlayer.App", "Views");
    }

    /// <summary>What a screen reader would say for a control: its name, or else the words inside it.</summary>
    private static string? NameOf(Control control)
    {
        if (AutomationProperties.GetName(control) is { } name && name.Trim().Length > 0) return name;
        if (control is ContentControl { Content: string content } && content.Trim().Length > 0) return content;
        if (control is MenuItem { Header: string header } && header.Trim().Length > 0) return header;
        if (AutomationProperties.GetLabeledBy(control) is TextBlock { Text: { Length: > 0 } label }) return label;
        return control.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
    }

    // What a person presses, moves, types in or chooses from. The parts inside another control's template are its own.
    private static IEnumerable<Control> Operable(Visual root) =>
        root.GetSelfAndVisualDescendants().OfType<Control>()
            .Where(c => c.TemplatedParent is null)
            .Where(c => c is Button or ToggleButton or CheckBox or RadioButton or ComboBox or Slider or TextBox or ListBox);

    [AvaloniaFact]
    public void EveryButtonAndEveryControlHasAName()
    {
        var main = Open();
        var unnamed = new List<string>();
        void Look(string where, Visual root)
        {
            foreach (var control in Operable(root))
                if (NameOf(control) is null) unnamed.Add($"{where}: {control.GetType().Name} {control.Name}");
        }

        Assert.True(Operable(main).Count() > 20, "the check should be seeing the buttons");
        Look("main window", main);
        main.Model.ShowAddressBoxCommand.Execute(null);
        main.Model.ReadyVersion = "9.9.9"; // the update card, with its buttons
        main.Model.ShowUpdateCard = true;
        Look("main window with the address box and the update card", main);

        main.Commands.Single(c => c.Name == "Preferences").Run();
        Look("settings", main.OpenSettings!);
        main.ShowTheme();
        foreach (var page in new[] { LibraryPageKind.Home, LibraryPageKind.Music, LibraryPageKind.Playlists })
        {
            main.ShowPage(page);
            Look($"the {page} page", main);
        }
        main.Commands.Single(c => c.Name == "Help Center").Run();
        main.Commands.Single(c => c.Name == "About RT Media Player").Run();
        foreach (var window in main.OwnedWindows.OfType<Window>()) Look(window.GetType().Name, window);

        Assert.True(unnamed.Count == 0, "No name for a screen reader:\n" + string.Join("\n", unnamed));
        foreach (var window in main.OwnedWindows.OfType<Window>().ToList()) window.Close();
        main.Close();
    }

    [AvaloniaFact]
    public void EveryItemInTheMenusHasWords()
    {
        var window = Open();
        var empty = new List<string>();
        foreach (var name in new[] { "FileMenu", "PlayMenu", "ViewMenu", "ToolsMenu", "HelpMenu" })
        {
            var menu = window.FindControl<MenuItem>(name)!;
            menu.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent) { Source = menu });
            foreach (var item in menu.Items.OfType<MenuItem>())
                if (NameOf(item) is null) empty.Add($"{name}: an item with no words");
        }
        Assert.True(empty.Count == 0, string.Join("\n", empty));
        window.Close();
    }

    /// <summary>Each Tab stop is a real stop, and the keyboard reaches every button, slider and list the mouse does.</summary>
    [AvaloniaFact]
    public void TheKeyboardReachesWhatTheMouseDoes()
    {
        var window = Open();
        var stuck = Operable(window)
            .Where(c => c.IsVisible && c.IsEffectivelyEnabled && c is not (TextBox { IsReadOnly: true } or ListBox)) // a list is reached through its items
            .Where(c => !c.Focusable || (c is Button or Slider or ComboBox or CheckBox && !KeyboardNavigation.GetIsTabStop(c)))
            .Select(c => $"{c.GetType().Name} {c.Name} {NameOf(c)}").ToList();
        Assert.True(stuck.Count == 0, "Not reachable with Tab:\n" + string.Join("\n", stuck));

        // And everything the mouse can do is also a command, which Ctrl+K reaches by name.
        Assert.Equal(window.Commands.Count, window.Commands.Select(c => c.Name).Distinct().Count());
        Assert.All(window.Commands, c => Assert.False(string.IsNullOrWhiteSpace(c.Shown)));
        window.Close();
    }

    /// <summary>
    /// Every word written into a window's layout is a row of the table. The layouts are read as text, since
    /// the words that are bound to the model are checked where the model says them.
    /// </summary>
    [Fact]
    public void EveryWordInTheLayoutsIsInTheTable()
    {
        var literal = new Regex(@"\b(Text|Content|Header|ToolTip\.Tip|Watermark|PlaceholderText|AutomationProperties\.Name|Title)=""([^""{][^""]*)""");
        var notWords = new HashSet<string> { "#", "RT Media Player", "×" };
        var missing = new List<string>();
        foreach (var file in Directory.GetFiles(SourceFolder(), "*.axaml"))
        foreach (Match match in literal.Matches(File.ReadAllText(file)))
        {
            var words = match.Groups[2].Value;
            if (!notWords.Contains(words) && Words.Row(words) is null) missing.Add($"{Path.GetFileName(file)}: {words}");
        }
        Assert.True(missing.Count == 0, "Not in the table:\n" + string.Join("\n", missing.Distinct()));
    }

    [AvaloniaFact]
    public void EveryCommandMenuAndMessageIsInTheTable()
    {
        var window = Open();
        var missing = new List<string>();
        foreach (var command in window.Commands)
        {
            var name = command.Name.IndexOf(": ", StringComparison.Ordinal) is var at and > 0 ? command.Name[..at] : command.Name;
            if (Words.Row(name) is null) missing.Add("command: " + name);
            if (command.Keys.Any(char.IsLower) && Words.Row(command.Keys) is null && !command.Keys.Contains('+') && command.Keys.Length > 5)
                missing.Add("keys: " + command.Keys);
        }
        foreach (var name in new[] { "FileMenu", "PlayMenu", "ViewMenu", "ToolsMenu", "HelpMenu" })
        {
            var menu = window.FindControl<MenuItem>(name)!;
            menu.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent) { Source = menu });
            foreach (var item in menu.Items.OfType<MenuItem>().Where(i => i.ToggleType != MenuItemToggleType.Radio))
                if (item.Header is string header && Words.Row(Words.In("en", header)) is null
                    && !Words.Phrases.Any(p => Words.In("es", p) == header || Words.In("fr", p) == header || Words.In("de", p) == header)
                    && !header.StartsWith("_About ") && !header.StartsWith("Restart") && !header.StartsWith("Get version"))
                    missing.Add($"{name}: {header}");
        }
        var model = window.Model;
        foreach (var list in new[] { model.RepeatChoices, model.SubtitleSizes, model.SubtitleColours })
        foreach (var item in list)
            if (Words.Row(item) is null) missing.Add("choice: " + item);
        foreach (var layout in Enum.GetNames<ReconMediaPlayer.Core.Session.PlayerLayout>())
            if (Words.Row(layout) is null) missing.Add("layout: " + layout);
        Assert.True(missing.Count == 0, "Not in the table:\n" + string.Join("\n", missing.Distinct()));
        window.Close();
    }

    /// <summary>Words on the bars are drawn at full strength: a faded word is one no theme was checked for.</summary>
    [Fact]
    public void NoWordsAreFadedInTheMainWindow()
    {
        var text = File.ReadAllText(Path.Combine(SourceFolder(), "MainWindow.axaml"));
        Assert.DoesNotMatch(@"Opacity=""0?\.[0-9]+""", text);
        Assert.DoesNotMatch(@"Property=""Opacity""", text);
    }

    [AvaloniaFact]
    public void SpanishSaysTheWindowAndEnglishComesBack()
    {
        var window = Open();
        var model = window.Model;
        try
        {
            model.LayoutIndex = 1;
            model.RepeatIndex = 2;
            model.SubtitleSizeIndex = 2;
            model.SubtitleColourIndex = 1;
            model.SelectedTheme = model.ThemeChoices.Single(t => t.Id == "parchment");
            model.ThemeModeIndex = 1;
            var play = window.FindControl<MenuItem>("PlayMenu")!;

            model.LanguageIndex = 2; // Automatic, English, Español

            Assert.Equal("es", Words.Code);
            Assert.Equal("_Archivo", window.FindControl<MenuItem>("FileMenu")!.Header);
            Assert.Equal("Reproduciendo", AutomationProperties.GetName(window.FindControl<Button>("NowButton")!));
            play.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent) { Source = play });
            Assert.Equal("_Reproducir", ((MenuItem)play.Items[0]!).Header);
            Assert.Equal("Claro", model.ThemeModes[1]);
            Assert.Equal("Repetir una", model.RepeatChoices[2]);
            Assert.Equal("Abre un archivo o una carpeta, o suéltalo aquí", model.Title);
            Assert.Contains(window.Commands, c => c.Shown == "Abrir archivo");

            // The pickers keep their places while their lists are said again.
            Assert.Equal((1, 2, 2, 1, "parchment"),
                (model.LayoutIndex, model.RepeatIndex, model.SubtitleSizeIndex, model.SubtitleColourIndex, model.SelectedTheme.Id));
            Assert.Equal(1, model.ThemeModeIndex);

            model.LanguageIndex = 3; // Français
            Assert.Equal("_Fichier", window.FindControl<MenuItem>("FileMenu")!.Header);
            model.LanguageIndex = 4; // Deutsch
            Assert.Equal("_Datei", window.FindControl<MenuItem>("FileMenu")!.Header);
            Assert.Equal("Wiederholung aus", model.RepeatChoices[0]);

            model.LanguageIndex = 1;
            Assert.Equal("en", Words.Code);
            Assert.Equal("_File", window.FindControl<MenuItem>("FileMenu")!.Header);
            Assert.Equal("Now playing", AutomationProperties.GetName(window.FindControl<Button>("NowButton")!));
            Assert.Equal("Repeat one", model.RepeatChoices[2]);
            Assert.Equal((1, 2, 2, 1, "parchment"),
                (model.LayoutIndex, model.RepeatIndex, model.SubtitleSizeIndex, model.SubtitleColourIndex, model.SelectedTheme.Id));
            Assert.Equal(1, model.ThemeModeIndex);
        }
        finally
        {
            model.LanguageIndex = 1;
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheLanguageIsPickedInSettingsAndRemembered()
    {
        var window = Open();
        try
        {
            window.Commands.Single(c => c.Name == "Preferences").Run();
            var settings = window.OpenSettings!;
            var picker = settings.GetVisualDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) == "Language");
            Assert.Equal(5, picker.ItemCount);

            picker.SelectedIndex = 4;

            Assert.Equal("de", window.Model.LanguageSetting);
            Assert.Equal("Sprache", settings.GetVisualDescendants().OfType<TextBlock>().First(t => t.Classes.Contains("heading")).Text);
            var kept = new ReconMediaPlayer.Core.Session.Settings();
            window.Model.Keep(kept);
            Assert.Equal("de", kept.Language);

            var other = new MainWindow(new PlayerEngine("--aout=dummy"));
            other.Model.Restore(new ReconMediaPlayer.Core.Session.Settings { Language = "fr" }, queue: false);
            Assert.Equal("fr", Words.Code);
            Assert.Equal(3, other.Model.LanguageIndex);
            other.Close();
        }
        finally
        {
            window.Model.LanguageIndex = 1;
            window.Close();
        }
    }
}
