using Avalonia.Threading;
using ReconMediaPlayer.Core.Theming;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.TestMedia;

[assembly: AvaloniaTestApplication(typeof(ReconMediaPlayer.App.Tests.TestApp))]
// One application for the whole run. With one per test, Avalonia 11.3 disposes the font manager and
// then runs the UI jobs still queued: a layout pass from an open window throws there, the test's
// services are never dropped, and every later window fails with no system fonts.
[assembly: Avalonia.Headless.AvaloniaTestIsolation(Avalonia.Headless.AvaloniaTestIsolationLevel.PerAssembly)]
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace ReconMediaPlayer.App.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

public sealed class MainWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static MainWindow Open()
    {
        var window = new MainWindow(new PlayerEngine("--aout=dummy"));
        window.Show();
        return window;
    }

    private MainWindow OpenRemembering(bool restoreQueue = true)
    {
        var store = new SessionStore(Path.Combine(_folder, "data"));
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), store, restoreQueue);
        window.Show();
        return window;
    }

    [AvaloniaFact]
    public async Task APastedAddressPlaysAndABadOneSaysWhy()
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "radio.wav"), seconds: 30);
        using var server = new LocalServer(_folder);
        var window = Open();
        window.Model.ShowAddressBoxCommand.Execute(null);
        Assert.True(window.Model.ShowAddress);
        Assert.True(window.FindControl<Border>("AddressPanel")!.IsVisible);

        window.Model.AddressText = "ftp://example.com/a.mp3";
        window.Model.OpenAddress();
        Assert.True(window.Model.ShowAddress); // stays open, with the reason
        Assert.Contains("http", window.Model.AddressProblem);

        window.Model.AddressText = server.Address("radio.wav");
        window.Model.OpenAddress();

        Assert.False(window.Model.ShowAddress);
        await Until(() => window.Model.IsPlaying && window.Model.DurationSeconds > 25);
        Assert.Equal(server.Address("radio.wav"), window.Model.Queue.Current!.Path);
        window.Close();
    }

    [AvaloniaFact]
    public async Task NothingReachesOutToAnAddressUntilThePersonPlaysIt()
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "radio.wav"), seconds: 30);
        using var server = new LocalServer(_folder);
        var list = Path.Combine(_folder, "radio.m3u8");
        File.WriteAllText(list, $"#EXTM3U\n#EXTINF:-1,Radio\n{server.Address("radio.wav")}\n");

        // A playlist naming an address is not played, and not asked either.
        var window = OpenRemembering();
        window.Model.Open([list]);
        await Task.Delay(1500);
        Assert.Equal(0, server.Requests);
        Assert.Contains("web address in a playlist", window.Model.Message);
        window.Close();

        // A pasted address is kept in the queue, and a new start only reads it back: no request,
        // no tags, until the person plays.
        window = OpenRemembering();
        window.Model.AddressText = server.Address("radio.wav");
        window.Model.OpenAddress();
        await Until(() => window.Model.IsPlaying);
        window.Model.StopCommand.Execute(null);
        var before = server.Requests;
        window.Close();

        var again = OpenRemembering();
        await Task.Delay(1500);
        Assert.Equal(server.Address("radio.wav"), again.Model.Queue.Items.Single().Path);
        Assert.Equal(before, server.Requests);
        again.Close();
    }

    private static void Run(MainWindow window, string command) => window.Commands.Single(c => c.Name == command).Run();

    [AvaloniaFact]
    public void TheHelpMenuIsInTheSuitesOrder()
    {
        var window = Open();

        var headers = window.FindControl<MenuItem>("HelpMenu")!.Items.OfType<MenuItem>().Select(i => (string)i.Header!).ToList();

        Assert.Equal(["_Help Center", "_Tutorial", "Check for _Updates…"], headers.Take(3));
        Assert.StartsWith("_About RT Media Player", headers[^1]);
        Assert.Equal(Avalonia.Input.Key.F1, window.Commands.Single(c => c.Name == "Help Center").Key);
        window.Close();
    }

    [AvaloniaFact]
    public void TheHelpCenterHasGuidesSearchesThemAndItsButtonsWork()
    {
        var window = Open();

        Run(window, "Help Center");

        var help = window.OpenHelp!;
        Assert.Equal("00-home", help.Listed[0].Id);
        Assert.Contains("RT Media Player Help", help.PageText);
        help.Search("subtitles");
        Assert.Contains("03-video", help.Listed.Select(g => g.Id));
        Assert.DoesNotContain("04-web-address", help.Listed.Select(g => g.Id));
        help.Search("zzzqq");
        Assert.Contains("No guide has all those words.", help.PageText);
        help.Search("settings");
        Assert.All(help.GetVisualDescendants().OfType<Button>(), b => Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(b)), "a button has no name"));

        help.Search("web address");
        help.FindDescendantOfType<ListBox>()!.SelectedItem = help.Listed.Single(g => g.Id == "04-web-address");
        var button = help.GetVisualDescendants().OfType<Button>().First(b => (b.Content as string) == "Open web address");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(window.Model.ShowAddress);

        Run(window, "Help Center"); // a second ask brings the same window forward
        Assert.Same(help, window.OpenHelp);
        help.Close();
        window.Close();
    }

    [AvaloniaFact]
    public void AboutSaysTheVersionAndHasTheLinksAndDetails()
    {
        var window = Open();

        Run(window, "About RT Media Player");

        var about = window.OpenAbout!;
        Assert.Equal(["Website", "What's new in this version", "Report a problem or suggest a feature", "Source code"], about.LinkNames);
        var texts = about.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
        Assert.Contains(texts, t => t.StartsWith("RT Media Player ") && t.Contains("VLC engine"));
        Assert.Contains(texts, t => t.StartsWith("©") && t.Contains("Recon Towers"));
        Assert.Equal("https://github.com/neogentrics/rt-media-player/releases/tag/v0.1.0-alpha.5", AppInfo.ReleaseNotes("0.1.0-alpha.5"));
        Assert.All(about.GetVisualDescendants().OfType<Button>(), b => Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(b))));
        about.Close();
        window.Close();
    }

    [AvaloniaFact]
    public void TheSupportButtonInAboutOpensThePatreonPageFromTheKeyboard()
    {
        var window = Open();
        Run(window, "About RT Media Player");
        var about = window.OpenAbout!;
        var opened = new List<string>();
        about.Browse = address => opened.Add(address.AbsoluteUri);
        var button = about.FindControl<Button>("PatreonButton")!;
        Assert.Equal("Support us on Patreon", button.Content);
        Assert.Empty(opened); // nothing is opened until it is pressed

        button.Focus();
        about.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);

        Assert.Equal(["https://www.patreon.com/ReconTowersSoftware"], opened);
        about.Close();
        window.Close();
    }

    [AvaloniaFact]
    public async Task TheTourIsOfferedOnceThenSkippedResumedFinishedAndLeavesNoPracticeSound()
    {
        var first = OpenRemembering();
        var card = first.FindControl<Border>("TutorialCard")!;
        Assert.True(card.IsVisible); // offered on the first start
        first.FindControl<Button>("TutorialSkip")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); // "Not now"
        Assert.False(card.IsVisible);
        first.Close();

        var second = OpenRemembering();
        Assert.False(second.FindControl<Border>("TutorialCard")!.IsVisible); // not offered again

        Run(second, "Tutorial"); // from Help: the first step
        card = second.FindControl<Border>("TutorialCard")!;
        Assert.True(card.IsVisible);
        Assert.Equal("Step 1 of 6", second.FindControl<TextBlock>("TutorialCount")!.Text);
        Assert.True(second.FindControl<Button>("TutorialPractice")!.IsVisible);
        Assert.All(card.GetVisualDescendants().OfType<Button>(), b => Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(b))));

        second.FindControl<Button>("TutorialPractice")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Until(() => second.Model.IsPlaying);
        Assert.Contains(second.Model.Queue.Items, i => i.Path.EndsWith("rt-media-player-practice-sound.wav"));

        second.FindControl<Button>("TutorialNext")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        second.FindControl<Button>("TutorialNext")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Step 3 of 6", second.FindControl<TextBlock>("TutorialCount")!.Text);
        second.FindControl<Button>("TutorialSkip")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); // leaves part way
        Assert.DoesNotContain(second.Model.Queue.Items, i => i.Path.EndsWith("rt-media-player-practice-sound.wav"));
        second.Close();

        var third = OpenRemembering();
        Run(third, "Tutorial"); // carries on where it stopped
        Assert.Equal("Step 3 of 6", third.FindControl<TextBlock>("TutorialCount")!.Text);
        for (var i = 0; i < 3; i++) third.FindControl<Button>("TutorialNext")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Done", third.FindControl<Button>("TutorialNext")!.Content);
        third.FindControl<Button>("TutorialNext")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(third.FindControl<Border>("TutorialCard")!.IsVisible);
        third.Close();

        var fourth = OpenRemembering();
        Run(fourth, "Tutorial"); // after finishing, from the start again
        Assert.Equal("Step 1 of 6", fourth.FindControl<TextBlock>("TutorialCount")!.Text);
        fourth.Close();
    }

    [AvaloniaFact]
    public async Task ReopeningLandsAtTheSameSecondAndWaitsForPlay()
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "one.wav"), seconds: 3);
        MediaFactory.WriteWav(Path.Combine(_folder, "two.wav"), seconds: 60);
        var first = OpenRemembering();
        first.Width = 900;
        first.Height = 600;
        first.Model.Open([Path.Combine(_folder, "one.wav"), Path.Combine(_folder, "two.wav")]);
        first.Model.NextCommand.Execute(null);
        await Until(() => first.Model.IsPlaying && first.Model.DurationSeconds > 50);
        first.Model.PositionSeconds = 30;
        await Until(() => first.Model.Engine.Position.TotalSeconds >= 30);
        first.Model.PlayPauseCommand.Execute(null);
        await Until(() => !first.Model.IsPlaying);
        first.Model.Volume = 35;
        first.Model.SubtitleColourIndex = 1;
        Assert.False(first.Model.HardwareDecoding); // off until chosen
        first.Model.HardwareDecoding = true;
        first.Close();

        var second = OpenRemembering();

        Assert.Equal(["one", "two"], second.Model.Queue.Items.Select(i => i.Title));
        Assert.Equal("two", second.Model.Queue.Current!.Title);
        Assert.InRange(second.Model.PositionSeconds, 29.5, 33);
        Assert.Equal(35, second.Model.Volume);
        Assert.Equal(1, second.Model.SubtitleColourIndex);
        Assert.True(second.Model.HardwareDecoding);
        Assert.True(second.Model.Engine.HardwareDecoding);
        Assert.Equal((900, 600), (second.Width, second.Height));
        Assert.Equal(PlayerState.Stopped, second.Model.Engine.State); // quiet until asked

        // Closing again without playing keeps the place.
        second.Close();
        var third = OpenRemembering();
        Assert.InRange(third.Model.PositionSeconds, 29.5, 33);

        third.Model.PlayPauseCommand.Execute(null);

        await Until(() => third.Model.IsPlaying);
        await Task.Delay(500);
        Assert.InRange(third.Model.Engine.Position.TotalSeconds, 29.5, 36);
        third.Close();
    }

    [AvaloniaFact]
    public async Task StartingWithAFileKeepsTheSettingsButNotTheOldQueue()
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "one.wav"), seconds: 20);
        var first = OpenRemembering();
        first.Model.Open([Path.Combine(_folder, "one.wav")]);
        await Until(() => first.Model.IsPlaying);
        first.Model.Muted = true;
        first.Close();

        var second = OpenRemembering(restoreQueue: false);

        Assert.Empty(second.Model.Queue.Items);
        Assert.True(second.Model.Muted);
        second.Close();
    }

    [AvaloniaFact]
    public void TheWindowHasTheAppIcon() => Assert.NotNull(Open().Icon);

    [AvaloniaFact]
    public void EveryControlHasAName()
    {
        var window = Open();
        Press(window, PhysicalKey.Comma, RawInputModifiers.Control);

        var tracks = ((Panel)((Flyout)window.FindControl<Button>("TracksButton")!.Flyout!).Content!).GetLogicalDescendants();
        var controls = window.GetLogicalDescendants().Concat(tracks).Concat(window.OpenSettings!.GetLogicalDescendants())
            .Where(c => c is Button or Slider or ComboBox or ListBox or TextBox)
            .Cast<Control>()
            .ToList();

        Assert.NotEmpty(controls);
        Assert.All(controls, c => Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(c))));
        window.Close();
    }

    private static List<MenuItem> Items(MainWindow window, string menu) =>
        window.FindControl<MenuItem>(menu)!.ItemsSource!.OfType<MenuItem>().ToList();

    private static void Click(MenuItem item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    [AvaloniaFact]
    public void TheMenuBarDoesWhatItSays()
    {
        var window = Open();

        Assert.Equal(["FileMenu", "PlayMenu", "ViewMenu", "ToolsMenu", "HelpMenu"],
            window.FindControl<Menu>("MainMenu")!.Items.Cast<MenuItem>().Select(m => m.Name));
        Assert.All(["FileMenu", "PlayMenu", "ViewMenu", "ToolsMenu", "HelpMenu"], m => Assert.NotEmpty(Items(window, m)));

        var playlist = Items(window, "ViewMenu")[0];
        Assert.True(playlist.IsChecked);
        Click(playlist);
        Assert.False(window.Model.ShowQueue);

        var modes = Items(window, "ViewMenu").Single(i => (string)i.Header! == "Light or _dark").ItemsSource!.Cast<MenuItem>().ToList();
        Click(modes.Single(m => (string)m.Header! == "Light"));
        var themes = Items(window, "ViewMenu").Single(i => (string)i.Header! == "_Theme").ItemsSource!.Cast<MenuItem>().ToList();
        Click(themes.Single(t => (string)t.Header! == "Forest"));
        Assert.Equal("forest-light", window.CurrentTheme.Id);
        window.Close();
    }

    [AvaloniaFact]
    public void SettingsOpensOnceAndFollowsTheTheme()
    {
        var window = Open();

        Click(Items(window, "ToolsMenu").Single(i => (string)i.Header! == "_Preferences…"));
        var settings = window.OpenSettings!;
        Press(window, PhysicalKey.Comma, RawInputModifiers.Control);
        Assert.Same(settings, window.OpenSettings);

        window.Model.SelectedTheme = window.Model.ThemeChoices.Single(t => t.Id == "forest");
        Assert.Equal(window.Background?.ToString(), settings.Background?.ToString());

        settings.Close();
        Assert.Null(window.OpenSettings);
        window.Close();
    }

    [AvaloniaFact]
    public async Task ThePlaylistShowsNumbersAndLengths()
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "one.wav"), seconds: 20);
        MediaFactory.WriteWav(Path.Combine(_folder, "two.wav"), seconds: 45);
        var window = Open();

        window.Model.Open([Path.Combine(_folder, "one.wav"), Path.Combine(_folder, "two.wav")]);
        await Until(() => window.Model.PlaylistSummary == "2 files · 1:05");

        Assert.Equal([(1, "0:20"), (2, "0:45")], window.Model.Queue.Items.Select(i => (i.Number, i.Details.Time)));
        window.Close();
    }

    private static void Choose(MainWindow window, PlayerLayout layout) => window.Model.LayoutIndex = (int)layout;

    private static bool Shown(MainWindow window, string name) => window.FindControl<Control>(name)!.IsVisible;

    [AvaloniaFact]
    public async Task ChangingTheLayoutDoesNotInterruptPlaying()
    {
        var song = Path.Combine(_folder, "song.wav");
        MediaFactory.WriteWav(song, seconds: 60);
        var window = Open();
        Assert.Equal(PlayerLayout.Library, window.CurrentLayout); // what a new copy starts with
        window.Model.Open([song]);
        await Until(() => window.Model.IsPlaying && window.Model.PositionSeconds > 0.5);

        foreach (var layout in new[] { PlayerLayout.Compact, PlayerLayout.Classic, PlayerLayout.Library })
        {
            var before = window.Model.Engine.Position;
            Choose(window, layout);
            Assert.Equal(layout == PlayerLayout.Library, Shown(window, "SideBar"));
            Assert.True(Shown(window, "ScreenFrame") && Shown(window, "QueuePanel"));
            await Until(() => window.Model.Engine.Position > before + TimeSpan.FromSeconds(0.3));
            Assert.True(window.Model.IsPlaying);
        }
        window.Close();
    }

    [AvaloniaFact]
    public void TheLayoutAndItsSizeAreRemembered()
    {
        var first = OpenRemembering();
        first.Width = 1100;
        Choose(first, PlayerLayout.Compact);
        Assert.Equal((560, 660), (first.Width, first.Height));
        first.Width = 500;
        first.Close();

        var second = OpenRemembering();
        Assert.Equal(PlayerLayout.Compact, second.CurrentLayout);
        Assert.Equal(500, second.Width);
        Choose(second, PlayerLayout.Classic);
        Assert.Equal(1100, second.Width);
        second.Close();
    }

    [AvaloniaFact]
    public async Task TheLibraryShowsThePlaylistAloneUntilThereIsSomethingToSee()
    {
        MediaFactory.WriteAvi(Path.Combine(_folder, "film.avi"), seconds: 5);
        var window = Open();
        var playlist = window.FindControl<Button>("PlaylistViewButton")!;

        playlist.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(Shown(window, "ScreenFrame"));
        Assert.True(Shown(window, "QueuePanel"));

        window.Model.Open([Path.Combine(_folder, "film.avi")]);
        await Until(() => window.Model.HasPicture);
        Assert.True(Shown(window, "ScreenFrame"));
        Assert.False(Shown(window, "QueuePanel")); // the film takes the room
        window.Close();
    }

    [AvaloniaFact]
    public void TheLibraryBottomBarKeepsTheCoverTheControlsAndTheExtrasOnOneLine()
    {
        var window = Open();
        Choose(window, PlayerLayout.Library);
        var line = new[] { "MiniInfo", "ButtonDock", "Extras" }
            .Select(name => window.FindControl<Control>(name)!).ToList();

        // One row, and none of them stretched over the seek bar's row.
        Assert.Single(line.Select(Grid.GetRow).Distinct());
        Assert.All(line, c => Assert.Equal(1, Grid.GetRowSpan(c)));
        Assert.True(Grid.GetRow(window.FindControl<Control>("SeekRow")!) > Grid.GetRow(line[1]));
        window.Close();
    }

    [AvaloniaFact]
    public void FullScreenLeavesEveryLayoutAsItWas()
    {
        var window = Open();
        foreach (var layout in Enum.GetValues<PlayerLayout>())
        {
            Choose(window, layout);
            Press(window, PhysicalKey.F);
            Assert.False(Shown(window, "TopBar") || Shown(window, "SideBar") || Shown(window, "QueuePanel"));
            Press(window, PhysicalKey.Escape);
            Assert.True(Shown(window, "TopBar") && Shown(window, "QueuePanel"));
            Assert.Equal(layout == PlayerLayout.Library, Shown(window, "SideBar"));
        }
        window.Close();
    }

    [AvaloniaFact]
    public async Task AFolderPlaysOneFileAfterAnother()
    {
        MediaFactory.WriteAvi(Path.Combine(_folder, "first.avi"), seconds: 1);
        MediaFactory.WriteWav(Path.Combine(_folder, "second.wav"), seconds: 6);
        var window = Open();

        window.Model.Open([_folder]);
        await Until(() => window.Model.HasPicture);
        Assert.Equal("first", window.Model.Title);

        await Until(() => window.Model.Title == "second" && window.Model.PositionSeconds > 0.5);
        Assert.False(window.Model.HasPicture);
        window.Close();
    }

    [AvaloniaFact]
    public async Task MovingThePositionSliderSeeks()
    {
        var path = Path.Combine(_folder, "tone.wav");
        MediaFactory.WriteWav(path, seconds: 8);
        var window = Open();
        window.Model.Open([path]);
        await Until(() => window.Model.IsPlaying && window.Model.DurationSeconds > 7);

        window.FindControl<Slider>("PositionSlider")!.Value = 5;

        await Until(() => window.Model.Engine.Position.TotalSeconds >= 5);
        window.Close();
    }

    [AvaloniaFact]
    public void FullScreenHidesTheTopBarAndComesBack()
    {
        var window = Open();
        var topBar = window.FindControl<Border>("TopBar")!;

        window.ToggleFullScreen();
        Assert.True(window.IsFullScreen);
        Assert.False(topBar.IsVisible);

        window.ToggleFullScreen();
        Assert.False(window.IsFullScreen);
        Assert.True(topBar.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void TheQueueButtonStillWorksAfterFullScreen()
    {
        var window = Open();
        var panel = window.FindControl<Border>("QueuePanel")!;
        window.Model.ShowQueue = true;

        window.ToggleFullScreen();
        Assert.False(panel.IsVisible);
        window.ToggleFullScreen();
        Assert.True(panel.IsVisible);

        window.Model.ShowQueue = false;
        Assert.False(panel.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public async Task AMissingFileIsSkippedWithAMessage()
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "here.wav"), seconds: 6);
        var list = Path.Combine(_folder, "list.m3u8");
        File.WriteAllText(list, "gone.wav\nhttp://example.invalid/radio\nhere.wav\n");
        var window = Open();

        window.Model.Open([list]);

        await Until(() => window.Model.Title == "here" && window.Model.PositionSeconds > 0.3);
        Assert.NotEmpty(window.Model.Message);
        window.Close();
    }

    [AvaloniaFact]
    public async Task AQueueOfBadFilesGivesUpEvenOnRepeat()
    {
        var list = Path.Combine(_folder, "list.m3u8");
        File.WriteAllText(list, "gone.wav\nalso-gone.wav\n");
        var window = Open();
        window.Model.RepeatIndex = 1;
        var changes = 0;
        window.Model.PropertyChanged += (_, e) => { if (e.PropertyName == "Title") changes++; };

        window.Model.Open([list]);
        await Task.Delay(1500);

        Assert.InRange(changes, 1, 3);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("broken.mp3", "noise")]
    [InlineData("broken.mp4", "noise")]
    [InlineData("broken.mp4", "empty")]
    [InlineData("broken.avi", "words")]
    [InlineData("broken.mp4", "cut short")]
    public async Task ABrokenFileInTheMiddleOfAQueueIsSkippedWithAMessage(string name, string kind)
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "a first.wav"), seconds: 1);
        MediaFactory.WriteWav(Path.Combine(_folder, "c last.wav"), seconds: 30);
        var junk = new byte[4096];
        new Random(1).NextBytes(junk);
        if (kind == "words") junk = "This is not a film."u8.ToArray();
        if (kind == "empty") junk = [];
        // The start of an MP4 and nothing else.
        if (kind == "cut short") junk = [0, 0, 0, 24, .. "ftypisom"u8, 0, 0, 2, 0, .. "isomiso2"u8];
        File.WriteAllBytes(Path.Combine(_folder, "b " + name), junk);
        var window = Open();

        window.Model.Open([_folder]);

        await Until(() => window.Model.Title == "c last" && window.Model.PositionSeconds > 0.5);
        Assert.Equal($"Can't play b {name}.", window.Model.Message);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task BrokenFilesOnRepeatDoNotGoRoundForEver(int repeat)
    {
        foreach (var name in new[] { "a.mp4", "b.mp3" })
        {
            var junk = new byte[4096];
            new Random(1).NextBytes(junk);
            File.WriteAllBytes(Path.Combine(_folder, name), junk);
        }
        var window = Open();
        window.Model.RepeatIndex = repeat;
        var opens = 0;
        window.Model.Engine.StateChanged += () => { if (window.Model.Engine.State == PlayerState.Opening) opens++; };

        window.Model.Open([_folder]);
        await Task.Delay(3000);
        var after = opens;
        await Task.Delay(2000);

        Assert.Equal(after, opens); // it has come to rest
        window.Close();
    }

    [AvaloniaFact]
    public async Task RepeatOnePlaysTheSameFileAgain()
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "a.wav"), seconds: 1);
        MediaFactory.WriteWav(Path.Combine(_folder, "b.wav"), seconds: 1);
        var window = Open();
        window.Model.RepeatIndex = 2;
        var starts = 0;
        window.Model.Engine.StateChanged += () => { if (window.Model.Engine.State == PlayerState.Playing) starts++; };

        window.Model.Open([_folder]);

        await Until(() => starts >= 3);
        Assert.Equal("a", window.Model.Title);
        window.Close();
    }

    [AvaloniaFact]
    public async Task RemovingTheOnePlayingMovesToTheNext()
    {
        foreach (var name in new[] { "a", "b", "c" }) MediaFactory.WriteWav(Path.Combine(_folder, name + ".wav"), seconds: 8);
        var window = Open();
        window.Model.Open([_folder]);
        await Until(() => window.Model.IsPlaying);

        window.Model.Remove([window.Model.Queue.Items[0]]);
        await Until(() => window.Model.Title == "b" && window.Model.IsPlaying);

        window.Model.ClearQueueCommand.Execute(null);
        await Until(() => !window.Model.IsPlaying);
        Assert.Empty(window.Model.Queue.Items);
        window.Close();
    }

    [AvaloniaFact]
    public async Task ASubtitleFileDroppedOnAPlayingVideoIsOffered()
    {
        var video = Path.Combine(_folder, "clip.avi");
        MediaFactory.WriteAvi(video, seconds: 20);
        var subtitles = Path.Combine(_folder, "other.srt");
        File.WriteAllText(subtitles, "1\n00:00:00,000 --> 00:00:19,000\nHello\n");
        var window = Open();
        window.Model.Open([video]);
        await Until(() => window.Model.IsPlaying && window.Model.PositionSeconds > 0.3);

        window.Model.Open([subtitles]);

        await Until(() =>
        {
            window.Model.RefreshTracks();
            return window.Model.SubtitleTracks.Count == 2;
        });
        Assert.Equal("Off", window.Model.SubtitleTracks[0].Name);
        Assert.Single(window.Model.Queue.Items); // the queue is untouched

        window.Model.SelectedSubtitle = window.Model.SubtitleTracks[0];
        await Until(() => window.Model.Engine.SubtitleTrack == -1);
        window.Close();
    }

    [AvaloniaFact]
    public async Task SubtitlesOpenedWithTheirVideoGoWithIt()
    {
        var video = Path.Combine(_folder, "clip.avi");
        MediaFactory.WriteAvi(video, seconds: 20);
        var subtitles = Path.Combine(_folder, "other.srt");
        File.WriteAllText(subtitles, "1\n00:00:00,000 --> 00:00:19,000\nHello\n");
        var window = Open();

        window.Model.Open([video, subtitles]);

        await Until(() =>
        {
            window.Model.RefreshTracks();
            return window.Model.SubtitleTracks.Count == 2;
        });
        Assert.Single(window.Model.Queue.Items);
        window.Close();
    }

    [AvaloniaFact]
    public async Task SubtitlesAddedToTheQueueAreNotQueuedOrListedTwice()
    {
        var video = Path.Combine(_folder, "clip.avi");
        MediaFactory.WriteAvi(video, seconds: 20);
        var subtitles = Path.Combine(_folder, "clip.srt"); // also found by itself
        File.WriteAllText(subtitles, "1\n00:00:00,000 --> 00:00:19,000\nHello\n");
        var window = Open();

        window.Model.Add([video, subtitles]);
        await Until(() => window.Model.IsPlaying && window.Model.PositionSeconds > 0.3);
        window.Model.Add([subtitles]);
        await Task.Delay(500);
        window.Model.RefreshTracks();

        Assert.Single(window.Model.Queue.Items);
        Assert.Equal(2, window.Model.SubtitleTracks.Count); // "Off" and the one file
        window.Close();
    }

    [AvaloniaFact]
    public async Task APlaylistWithFilesOnAnotherComputerAsksFirst()
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "here.wav"), seconds: 20);
        var list = Path.Combine(_folder, "list.m3u8");
        File.WriteAllText(list, "//elsewhere.invalid/share/there.wav\nhere.wav\n");
        var window = Open();

        window.Model.Open([list]);

        Assert.Equal("This playlist uses files on elsewhere.invalid. Open them?", window.Model.Question);
        Assert.Null(window.Model.Queue.Current);
        Assert.Null(window.Model.Engine.Path); // nothing was touched

        window.Model.LeaveThemCommand.Execute(null);

        await Until(() => window.Model.IsPlaying && window.Model.Title == "here");
        Assert.Equal("", window.Model.Question);
        window.Close();
    }

    [AvaloniaFact]
    public async Task SayingYesLetsThemBeOpened()
    {
        var list = Path.Combine(_folder, "list.m3u8");
        File.WriteAllText(list, "//elsewhere.invalid/share/there.wav\n");
        var window = Open();
        window.Model.Open([list]);

        window.Model.OpenThemCommand.Execute(null);

        // There is no such computer, so opening it is tried and fails.
        await Until(() => window.Model.Message == "Can't play there.wav.");
        window.Close();
    }

    [AvaloniaFact]
    public void ClearingTheQueueDropsTheQuestion()
    {
        var list = Path.Combine(_folder, "list.m3u8");
        File.WriteAllText(list, "//elsewhere.invalid/share/there.wav\n");
        var window = Open();
        window.Model.Open([list]);

        window.Model.ClearQueueCommand.Execute(null);

        Assert.Equal("", window.Model.Question);
        window.Close();
    }

    [AvaloniaFact]
    public async Task TagsAndCoverAreShownAndTheFileNameStandsInWithoutThem()
    {
        var tagged = Path.Combine(_folder, "tagged.wav");
        MediaFactory.WriteWav(tagged, seconds: 20);
        using (var file = TagLib.File.Create(tagged))
        {
            file.Tag.Title = "A Song";
            file.Tag.Performers = ["A Band"];
            file.Tag.Album = "A Record";
            file.Tag.Pictures = [new TagLib.Picture(new TagLib.ByteVector(OnePixelPng)) { Type = TagLib.PictureType.FrontCover }];
            file.Save();
        }
        var plain = Path.Combine(_folder, "plain.wav");
        MediaFactory.WriteWav(plain, seconds: 20);
        var window = Open();

        window.Model.Open([tagged, plain]);

        await Until(() => window.Model.Cover is not null);
        Assert.Equal("A Song", window.Model.Title);
        Assert.Equal("A Band — A Record", window.Model.Details);

        window.Model.NextCommand.Execute(null);

        await Until(() => window.Model.IsPlaying);
        Assert.Equal("plain", window.Model.Title);
        Assert.Equal("", window.Model.Details);
        Assert.Null(window.Model.Cover);
        window.Close();
    }

    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private static void Press(MainWindow window, PhysicalKey key, RawInputModifiers with = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, with);
        window.KeyReleaseQwerty(key, with);
    }

    [AvaloniaFact]
    public async Task TheKeyboardRunsThePlayer()
    {
        var song = Path.Combine(_folder, "song.wav");
        MediaFactory.WriteWav(song, seconds: 60);
        var window = Open();
        window.Model.Open([song]);
        await Until(() => window.Model.IsPlaying && window.Model.DurationSeconds > 50);

        Press(window, PhysicalKey.ArrowRight);
        Press(window, PhysicalKey.ArrowRight, RawInputModifiers.Control);
        await Until(() => window.Model.Engine.Position.TotalSeconds > 34);
        Press(window, PhysicalKey.Space);
        await Until(() => !window.Model.IsPlaying);

        Press(window, PhysicalKey.ArrowDown);
        Assert.Equal(75, window.Model.Volume);
        Press(window, PhysicalKey.M);
        Assert.True(window.Model.Muted);
        Press(window, PhysicalKey.BracketRight);
        Assert.Equal(1.25, window.Model.Speed);
        Press(window, PhysicalKey.Q);
        Assert.False(window.Model.ShowQueue);
        Press(window, PhysicalKey.F);
        Assert.True(window.IsFullScreen);
        Press(window, PhysicalKey.Escape);
        Assert.False(window.IsFullScreen);
        window.Close();
    }

    [AvaloniaFact]
    public void SpaceStillWorksAButtonReachedWithTab()
    {
        var window = Open();
        var mute = window.GetLogicalDescendants().OfType<ToggleButton>()
            .Single(b => AutomationProperties.GetName(b) == "Mute");
        mute.Focus(NavigationMethod.Tab);

        Press(window, PhysicalKey.Space);

        Assert.True(window.Model.Muted); // the button was pressed, not play/pause
        window.Close();
    }

    [AvaloniaFact]
    public void ACommandIsFoundByNameAndRun()
    {
        var window = Open();

        Press(window, PhysicalKey.K, RawInputModifiers.Control);
        Assert.True(window.IsPaletteOpen);
        window.KeyTextInput("unmu");
        Press(window, PhysicalKey.Enter);

        Assert.False(window.IsPaletteOpen);
        Assert.True(window.Model.Muted);

        // Letters typed into the search are not shortcuts.
        Press(window, PhysicalKey.K, RawInputModifiers.Control);
        Press(window, PhysicalKey.M);
        Assert.True(window.Model.Muted);
        Press(window, PhysicalKey.Escape);
        Assert.False(window.IsPaletteOpen);
        window.Close();
    }

    [AvaloniaFact]
    public void NoTwoCommandsShareAKey()
    {
        var window = Open();

        var keys = window.Commands.Where(c => c.Key != Key.None).Select(c => (c.Key, c.With)).ToList();

        Assert.Equal(keys.Count, keys.Distinct().Count());
        window.Close();
    }

    [AvaloniaFact]
    public void EveryThemeAndLookCanBePutOn()
    {
        var window = Open();

        foreach (var choice in window.Model.ThemeChoices)
            foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark })
                for (var look = 0; look < window.Model.LookChoices.Count; look++)
                {
                    window.Model.SelectedTheme = choice;
                    window.Model.ThemeModeIndex = (int)mode;
                    window.Model.LookIndex = look;
                    Dispatcher.UIThread.RunJobs();
                    var family = ReconThemes.Families.Single(f => f.Id == choice.Id);
                    Assert.Equal(family.For(mode == ThemeMode.Dark), window.CurrentTheme.Id);
                    // Only Glass has a coloured desk behind the bars, and High Contrast never does.
                    Assert.Equal(look == 2 && choice.Id != "contrast", window.Skin.Desk is not null);
                }
        Assert.Contains(window.Commands, c => c.Name == "Theme: Recon");
        Assert.Contains(window.Commands, c => c.Name == "Theme: Dark");
        window.Close();
    }

    /// <summary>A chosen typeface reaches every window through one resource, and the files it names are in the app.</summary>
    [AvaloniaFact]
    public void ATypefaceIsChosenForEveryWindow()
    {
        var window = Open();
        var all = ReconMediaPlayer.Core.Theming.Typefaces.All;
        Assert.Equal(all.Count, window.Model.TypefaceChoices.Count);
        foreach (var family in all.Skip(1))
        {
            window.Model.TypefaceIndex = all.ToList().IndexOf(family);
            Assert.Equal(family.Family, window.FontFamily.Name);
            Assert.Contains(window.Commands, c => c.Name == $"Typeface: {family.Label}");
            foreach (var file in new[] { "Regular", "Bold" })
                Assert.Contains(Avalonia.Platform.AssetLoader.GetAssets(new Uri($"avares://RTMediaPlayer/Assets/fonts/{family.Folder}/"), null)
                    .Select(u => Path.GetFileName(u.LocalPath)), name => name.Contains(file));
        }
        window.Model.TypefaceIndex = 0; // the player's own again
        Assert.NotEqual("Lexend", window.FontFamily.Name);
        window.Close();
    }

    /// <summary>
    /// Kept from one run to the next. Read from the store, not by opening a second window: the test
    /// platform has no real fonts, so it can't lay out a window in an embedded family.
    /// </summary>
    [AvaloniaFact]
    public void TheTypefaceIsKept()
    {
        var first = OpenRemembering();
        first.Model.TypefaceIndex = 2;
        first.Close();
        var kept = new SessionStore(Path.Combine(_folder, "data")).Load();
        Assert.Equal(ReconMediaPlayer.Core.Theming.Typefaces.All[2].Id, kept.Typeface);
        Application.Current!.Resources.Remove("ContentControlThemeFontFamily");
        Assert.Equal("default", new Settings().Typeface);
        Assert.Same(ReconMediaPlayer.Core.Theming.Typefaces.Default, ReconMediaPlayer.Core.Theming.Typefaces.Find("gone"));
    }

    [AvaloniaFact]
    public void TheThemeComesBack()
    {
        var first = OpenRemembering();
        first.Model.SelectedTheme = first.Model.ThemeChoices.Single(c => c.Id == "parchment");
        first.Model.ThemeModeIndex = (int)ThemeMode.Light;
        first.Model.LookIndex = 1;
        first.Close();

        var second = OpenRemembering();

        Assert.Equal("sepia", second.CurrentTheme.Id);
        Assert.Equal((int)ThemeMode.Light, second.Model.ThemeModeIndex);
        Assert.Equal(1, second.Model.LookIndex);
        second.Close();
    }

    /// <summary>A theme that was taken out is replaced, and the person is told once.</summary>
    [AvaloniaFact]
    public void ARemovedThemeIsReplacedAndSaidOnce()
    {
        new SessionStore(Path.Combine(_folder, "data")).Save(new Settings { Theme = "dusk" });

        var first = OpenRemembering();

        Assert.Equal("plum", first.CurrentTheme.Id);
        Assert.Equal("Dusk is now Plum. You can change it under Theme.", first.Model.Message);
        first.Close();
        var second = OpenRemembering();
        Assert.Equal("plum", second.CurrentTheme.Id);
        Assert.DoesNotContain("Dusk", second.Model.Message);
        second.Close();
    }

    /// <summary>Screws on steel, a running light on neon, the case round an old monitor; calm visuals stops what moves.</summary>
    [AvaloniaFact]
    public void TheLooksDrawTheirTrimAndStopItOnRequest()
    {
        var window = Open();
        var top = window.FindControl<LookTrim>("TopTrim")!;
        var around = window.FindControl<LookTrim>("CaseTrim")!;
        window.Model.CalmVisuals = false;

        window.Model.LookIndex = (int)Look.Metallic;
        Assert.Equal((TrimKind.Screws, false), (top.Kind, top.Runs));
        window.Model.LookIndex = (int)Look.Neon;
        Assert.Equal((TrimKind.Light, true), (top.Kind, top.Runs));
        window.Model.LookIndex = (int)Look.Retro;
        Assert.Equal((TrimKind.Case, true), (around.Kind, around.Runs));
        Assert.False(top.Runs);
        window.Model.CalmVisuals = true;
        Assert.False(around.Runs);
        window.Model.LookIndex = (int)Look.Solid;
        Assert.Equal((TrimKind.None, TrimKind.None), (top.Kind, around.Kind));
        // Pill buttons, but a tick box stays a box.
        window.Model.LookIndex = (int)Look.Matte;
        Assert.Equal(new CornerRadius(99), window.Resources["ControlCornerRadius"]);
        Assert.Equal(new CornerRadius(5), window.Resources["FieldCornerRadius"]);
        window.Close();
    }

    private static async Task Until(Func<bool> condition)
    {
        var end = DateTime.UtcNow.AddSeconds(20);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            await Task.Delay(20);
        }
    }
}
