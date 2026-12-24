using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.App.Tests;

public sealed class LibraryPageTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-pages-").FullName;
    private readonly List<MainWindow> _windows = [];

    public void Dispose()
    {
        foreach (var window in _windows) window.Close();
        Dispatcher.UIThread.RunJobs();
        Directory.Delete(_folder, recursive: true);
    }

    private string Music => Path.Combine(_folder, "music");

    private string Song(string name, string artist, string album, int seconds = 30)
    {
        Directory.CreateDirectory(Music);
        var path = Path.Combine(Music, name + ".wav");
        MediaFactory.WriteWav(path, seconds: seconds);
        using var file = TagLib.File.Create(path);
        file.Tag.Title = name;
        file.Tag.Performers = [artist];
        file.Tag.Album = album;
        file.Save();
        return path;
    }

    private MainWindow Open()
    {
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), new SessionStore(Path.Combine(_folder, "data")));
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.Show();
        _windows.Add(window);
        return window;
    }

    private static T In<T>(MainWindow window, string name) where T : Control =>
        window.FindControl<LibraryView>("LibraryPages")!.FindControl<T>(name)!;

    private static void Press(Control button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 200 && !done(); i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(50);
        }
        Assert.True(done());
    }

    [AvaloniaFact]
    public async Task AFolderFillsTheLibraryAndItsPages()
    {
        Song("beta", "Ada", "Second");
        Song("alpha", "Ben", "First");
        var window = Open();
        await window.Model.Library.AddFolder(Music);

        window.ShowPage(LibraryPageKind.Music);
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.FindControl<LibraryView>("LibraryPages")!.IsVisible);
        Assert.False(window.FindControl<Control>("QueuePanel")!.IsVisible);
        Assert.Equal(["alpha", "beta"], window.Model.Library.Songs.Select(r => r.Title));
        window.Model.Library.Search = "ada";
        Assert.Equal(["beta"], window.Model.Library.Songs.Select(r => r.Title));
        window.Model.Library.Search = "";
        window.Model.Library.Tab = 1;
        Assert.Equal(["First", "Second"], window.Model.Library.Tiles.Select(t => t.Name));
        window.Model.Library.Open(window.Model.Library.Tiles[1]);
        Assert.Equal(["beta"], window.Model.Library.Songs.Select(r => r.Title));
        window.Model.Library.Back();

        window.ShowPage(LibraryPageKind.Home);
        Assert.False(In<Button>(window, "PlayAllButton").IsVisible);
        window.Model.Library.Search = "ada";
        Dispatcher.UIThread.RunJobs();
        Assert.True(In<ListBox>(window, "SongList").IsVisible);
        Assert.Equal(["beta"], window.Model.Library.Songs.Select(r => r.Title));
        window.ShowPage(LibraryPageKind.Music);
        window.Model.Library.Tab = 0;
        Dispatcher.UIThread.RunJobs();

        Press(In<Button>(window, "PlayAllButton"));
        Assert.Equal(["alpha", "beta"], window.Model.Queue.Items.Select(i => i.Title));
        Assert.False(window.Model.HasUnsavedPlaylist);
    }

    [AvaloniaFact]
    public async Task WhatIsPlayedShowsOnHomeAndCanBeForgotten()
    {
        var path = Song("alpha", "Ben", "First");
        var window = Open();
        window.Model.Open([path]);
        await Until(() => window.Model.Library.Recent.Count == 1);
        window.Close();
        Dispatcher.UIThread.RunJobs();

        var again = Open();
        Assert.Equal("alpha", again.Model.Library.Recent.Single().Title);

        again.Model.RememberRecent = false;
        Assert.Empty(again.Model.Library.Recent);
        again.Model.Open([path]);
        await Until(() => again.Model.Queue.Current?.Details.Title == "alpha");
        Assert.Empty(again.Model.Library.Recent);
    }

    [AvaloniaFact]
    public void PlaylistsAreMadeRenamedAndDeletedApartFromTheQueue()
    {
        var path = Song("alpha", "Ben", "First");
        var window = Open();
        window.ShowPage(LibraryPageKind.Playlists);
        window.Model.Add([path]);
        window.ShowPage(LibraryPageKind.Playlists);
        var name = In<TextBox>(window, "NameBox");
        var list = In<ListBox>(window, "SavedList");

        name.Text = "Road";
        Press(In<Button>(window, "FromQueueButton"));
        var made = window.Model.Library.Playlists.Single();
        Assert.Equal("Road", made.Name);

        list.SelectedItem = made;
        name.Text = "Trip";
        Press(In<Button>(window, "RenameListButton"));
        Assert.Equal("Trip", window.Model.Library.Playlists.Single().Name);

        window.ConfirmDelete = _ => Task.FromResult(false);
        list.SelectedItem = window.Model.Library.Playlists.Single();
        Press(In<Button>(window, "DeleteListButton"));
        Assert.Single(window.Model.Library.Playlists);

        window.ConfirmDelete = _ => Task.FromResult(true);
        list.SelectedItem = window.Model.Library.Playlists.Single();
        Press(In<Button>(window, "DeleteListButton"));
        Assert.Empty(window.Model.Library.Playlists);
        Assert.Single(window.Model.Queue.Items);
        Assert.True(File.Exists(path));
    }

    [AvaloniaFact]
    public void TheThemeButtonOpensThePickerAndSettingsListsTheFolders()
    {
        var window = Open();
        Press(window.FindControl<Button>("ThemeButton")!);
        var picker = window.OpenTheme!;
        var forest = window.Model.ThemeChoices.Single(c => c.Id == "forest");
        picker.FindControl<StackPanel>("ThemeGroups")!.Children.OfType<ListBox>().First().SelectedItem = forest;
        picker.FindControl<ListBox>("Modes")!.SelectedIndex = 2; // Dark
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("forest", window.CurrentTheme.Id);

        window.Commands.Single(c => c.Name == "Preferences").Run();
        var outputs = window.OpenSettings!.FindControl<ComboBox>("OutputBox")!;
        Assert.Equal(0, outputs.SelectedIndex);
        picker.Close();
        window.OpenSettings!.Close();
    }

    [AvaloniaFact]
    public async Task AFinishedSongCountsAndTheSmartListsFollow()
    {
        Song("alpha", "Ben", "First", seconds: 1);
        var window = Open();
        await window.Model.Library.AddFolder(Music);
        window.ShowPage(LibraryPageKind.Music);
        Dispatcher.UIThread.RunJobs();
        Press(In<Button>(window, "PlayAllButton"));
        await Until(() => window.Model.Library.All.Single().Plays == 1);

        window.ShowPage(LibraryPageKind.Playlists);
        var library = window.Model.Library;
        Assert.Equal(["Recently added", "Most played", "Never played"], library.Smart.Select(r => r.Name));
        library.Open(library.Smart[1]);
        Dispatcher.UIThread.RunJobs();
        Assert.True(In<ListBox>(window, "SongList").IsVisible);
        Assert.False(In<Control>(window, "ListsPanel").IsVisible);
        Assert.Equal(["alpha"], library.Songs.Select(r => r.Title));
        library.Back();
        library.Open(library.Smart[2]);
        Assert.Empty(library.Songs);
        library.Back();
        Dispatcher.UIThread.RunJobs();
        Assert.True(In<Control>(window, "ListsPanel").IsVisible);

        window.Model.RememberRecent = false;
        Assert.Equal(0, library.All.Single().Plays);
    }
}
