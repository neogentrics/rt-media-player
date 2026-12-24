using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.App.Tests;

public sealed class PopupTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-popups-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private MainWindow Open()
    {
        var store = new SessionStore(_folder);
        store.Save(new Settings { TutorialSkipped = true, SeenVersion = "9.0.0" });
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), store);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [AvaloniaFact]
    public void ThePopupsMatchEachOtherAndGrowWithThePlayer()
    {
        var window = Open();
        window.Width = 1200;
        window.Height = 800;
        Dispatcher.UIThread.RunJobs();
        foreach (var name in new[] { "Preferences", "Help Center", "About RT Media Player" }) window.Commands.Single(c => c.Name == name).Run();
        window.ShowTheme();
        var popups = new Window[] { window.OpenSettings!, window.OpenHelp!, window.OpenAbout!, window.OpenTheme! };
        var first = popups[0].Width;
        Assert.InRange(first, 640, 1200);
        Assert.All(popups, p => Assert.Equal(first, p.Width));
        Assert.All(popups, p => Assert.Equal(popups[0].Height, p.Height));

        window.Width = 1600;
        Dispatcher.UIThread.RunJobs();
        Assert.All(popups, p => Assert.True(p.Width > first, $"{p.Title} stayed {p.Width} wide"));
        foreach (var popup in popups) popup.Close();
        window.Close();
    }

    [AvaloniaFact]
    public void EscClosesEveryPopupWithoutClickingInItFirst()
    {
        var window = Open();
        window.FindControl<Button>("PreferencesButton")!.Focus();
        var open = new (string Command, Func<Window?> Popup)[]
        {
            ("Preferences", () => window.OpenSettings),
            ("Help Center", () => window.OpenHelp),
            ("About RT Media Player", () => window.OpenAbout),
        };
        foreach (var (command, popup) in open)
        {
            window.Commands.Single(c => c.Name == command).Run();
            Dispatcher.UIThread.RunJobs();
            popup()!.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(popup() is null, $"{command} stayed open");
        }
        // And the player has its keys again, with nothing clicked.
        window.KeyPressQwerty(PhysicalKey.F1, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(window.OpenHelp);
        window.OpenHelp!.Close();
        window.Close();
    }

    [AvaloniaFact]
    public void SpaceDoesNotPressTheLastClickedButtonAgain()
    {
        var window = Open();
        window.FindControl<Button>("PreferencesButton")!.Focus();
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Null(window.OpenSettings);
        window.Close();
    }

    [AvaloniaFact]
    public void PreferencesStartsWithGeneralAndAppearanceAndOpensFromItsGear()
    {
        var window = Open();
        window.FindControl<Button>("PreferencesButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        var sections = window.OpenSettings!.FindControl<TabControl>("Sections")!.Items.OfType<TabItem>().Select(t => (string)t.Header!).ToList();
        Assert.Equal(["General", "Appearance", "Playback", "Sound"], sections.Take(4));
        Assert.Contains("Accessibility", sections);
        Assert.Equal("Updates", sections[^1]);
        window.Close();
    }

    [AvaloniaFact]
    public async Task TheNoteOnTheScreenGoesAwayByItselfOrWhenClosed()
    {
        var window = Open();
        window.NoteStays = TimeSpan.FromMilliseconds(100);
        window.Model.Message = "A note";
        var end = DateTime.UtcNow.AddSeconds(20);
        while (window.Model.Message.Length > 0)
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(20);
        }

        window.NoteStays = TimeSpan.FromMinutes(5);
        window.Model.Message = "Another";
        window.FindControl<Button>("NoteCloseButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("", window.Model.Message);
        window.Close();
    }

    [AvaloniaFact]
    public void SapphireIsCrystalsBlueVersion()
    {
        var window = Open();
        var model = window.Model;
        Assert.DoesNotContain(Look.Sapphire.Label(), model.ShownLooks);
        model.ShownLookIndex = model.ShownLooks.ToList().IndexOf(Look.Crystal.Label());
        Assert.True(model.CanBeBlue);
        model.BlueVersion = true;
        Assert.Equal((int)Look.Sapphire, model.LookIndex);
        Assert.Equal(Look.Crystal.Label(), model.ShownLooks[model.ShownLookIndex]);
        model.BlueVersion = false;
        Assert.Equal((int)Look.Crystal, model.LookIndex);
        model.ShownLookIndex = 0;
        Assert.False(model.CanBeBlue);

        window.ShowTheme();
        var lists = window.OpenTheme!.FindControl<StackPanel>("ThemeGroups")!.Children.OfType<ListBox>().ToList();
        Assert.Equal(ReconThemes.Groups.Count, lists.Count);
        Assert.Equal(model.ThemeChoices.Count, lists.Sum(l => l.ItemCount));
        window.Close();
    }
}
