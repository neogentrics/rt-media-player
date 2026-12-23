using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.Core.Library;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.App.Views;

// What the library's buttons and lists do.
public partial class MainWindow
{
    /// <summary>Asks before a playlist is deleted. Tests answer for themselves.</summary>
    public Func<string, Task<bool>>? ConfirmDelete { get; set; }

    private LibraryViewModel Shelves => Model.Library;

    private void SetUpLibrary()
    {
        var view = LibraryPages;
        view.DataContext = Shelves;
        ConfirmDelete ??= AskDelete;
        Shelves.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LibraryViewModel.Page) && _skin is not null) ApplyLayout();
        };
        Model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.LanguageSetting)) Shelves.Retranslate();
        };

        var songs = view.FindControl<ListBox>("SongList")!;
        var tiles = view.FindControl<ListBox>("TileList")!;
        var recent = view.FindControl<ListBox>("RecentList")!;
        var saved = view.FindControl<ListBox>("SavedList")!;
        var smart = view.FindControl<ListBox>("SmartList")!;
        var name = view.FindControl<TextBox>("NameBox")!;
        Button Named(string id) => view.FindControl<Button>(id)!;

        Named("BackButton").Click += (_, _) => Shelves.Back();
        Named("PlayAllButton").Click += (_, _) => Model.PlayEntries(LibraryViewModel.Entries(Shelves.Listed()));
        Named("ShuffleAllButton").Click += (_, _) => Model.PlayEntries(LibraryViewModel.Entries(Shelves.Listed()), shuffle: true);
        Named("AddFolderButton").Click += async (_, _) => await PickLibraryFolder(this);
        Named("OpenFileButton").Click += async (_, _) => OpenItems(await PickFiles(Words.T("Open")));
        Named("ClearRecentButton").Click += (_, _) => Shelves.Recent = [];

        // Songs and videos: the whole list is queued, from the one chosen.
        void PlayFrom(SongRow row) =>
            Model.PlayEntries(LibraryViewModel.Entries(Shelves.Songs.Select(r => r.Item)), Shelves.Songs.ToList().IndexOf(row));
        OnChosen(songs, item => PlayFrom((SongRow)item));
        songs.ContextRequested += (_, e) => ShowSongMenu(songs, e);
        OnChosen(tiles, item => Shelves.Open((GroupTile)item));
        OnChosen(recent, item => Model.Open([((RecentEntry)item).Path]));

        // A smart list opens with one click, or Enter.
        smart.Tapped += (_, e) =>
        {
            if ((e.Source as Control)?.DataContext is SmartRow row) Shelves.Open(row);
        };
        smart.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Enter || smart.SelectedItem is not SmartRow row) return;
            Shelves.Open(row);
            e.Handled = true;
        });

        SavedPlaylist? Chosen() => saved.SelectedItem as SavedPlaylist;
        void Play(SavedPlaylist list) => Model.Open([list.Path]);
        OnChosen(saved, item => Play((SavedPlaylist)item));
        Named("PlayListButton").Click += (_, _) =>
        {
            if (Chosen() is { } list) Play(list);
        };
        Named("QueueListButton").Click += (_, _) =>
        {
            if (Chosen() is { } list) Model.Add([list.Path]);
        };

        void New(IEnumerable<QueueItem> items)
        {
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                Shelves.Status = Words.T("Type a name for the playlist first.");
                name.Focus();
                return;
            }
            if (Shelves.Change(() => Shelves.Shelf.Create(name.Text, items))) name.Text = "";
        }
        Named("NewListButton").Click += (_, _) => New([]);
        Named("FromQueueButton").Click += (_, _) => New(Model.Queue.Items.Where(i => i.Path != Model.PracticePath));
        Named("RenameListButton").Click += (_, _) =>
        {
            if (Chosen() is not { } list) return;
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                Shelves.Status = Words.T("Type the new name in the box, then choose Rename.");
                name.Focus();
            }
            else if (Model.RenamePlaylist(list, name.Text)) name.Text = "";
        };
        Named("DeleteListButton").Click += async (_, _) =>
        {
            if (Chosen() is { } list && await ConfirmDelete!(list.Name)) Model.DeletePlaylist(list);
        };
        Named("ImportButton").Click += async (_, _) =>
        {
            var picked = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Words.T("Import a playlist"),
                AllowMultiple = true,
                FileTypeFilter =
                    [new FilePickerFileType(Words.T("Playlist")) { Patterns = M3u.Extensions.Select(x => "*" + x).ToList() }]
            });
            foreach (var path in LocalPaths(picked)) Shelves.Change(() => Shelves.Shelf.Import(path));
        };
        Named("ExportListButton").Click += async (_, _) =>
        {
            if (Chosen() is { } list && await PickPlaylistPath() is { } path)
                Shelves.Change(() => PlaylistShelf.Export(list, path));
        };
    }

    // Double click or Enter on a row.
    private static void OnChosen(ListBox list, Action<object> act)
    {
        list.DoubleTapped += (_, e) =>
        {
            if ((e.Source as Control)?.DataContext is { } item && list.Items.Contains(item)) act(item);
        };
        list.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Enter || list.SelectedItem is not { } item) return;
            act(item);
            e.Handled = true;
        });
    }

    private void ShowSongMenu(ListBox songs, ContextRequestedEventArgs e)
    {
        // A right click on a row that isn't picked picks it first.
        if ((e.Source as Control)?.DataContext is SongRow under && !songs.SelectedItems!.Contains(under))
            songs.SelectedItem = under;
        var chosen = Shelves.Songs.Where(r => songs.SelectedItems!.Contains(r)).ToList();
        if (chosen.Count == 0) return;
        var items = LibraryViewModel.Entries(chosen.Select(r => r.Item));

        var menu = new ContextMenu();
        MenuItem Entry(string text, Action act)
        {
            var entry = new MenuItem { Header = text };
            entry.Click += (_, _) => act();
            return entry;
        }
        menu.Items.Add(Entry(Words.T("Play"), () => Model.PlayEntries(items)));
        menu.Items.Add(Entry(Words.T("Add to the play queue"), () => Model.QueueEntries(items)));
        var to = new MenuItem { Header = Words.T("Add to playlist") };
        foreach (var list in Shelves.Shelf.All())
            to.Items.Add(Entry(list.Name, () => Model.AddToPlaylist(list, items)));
        to.IsEnabled = to.Items.Count > 0;
        menu.Items.Add(to);
        menu.Open(songs);
        e.Handled = true;
    }

    /// <summary>Picks a folder and adds it to the library.</summary>
    private async Task PickLibraryFolder(Window owner)
    {
        var picked = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = Words.T("Add a library folder"),
            AllowMultiple = true
        });
        foreach (var path in LocalPaths(picked)) await Shelves.AddFolder(path);
    }

    private async Task<bool> AskDelete(string name)
    {
        var delete = new Button { Content = Words.T("Delete") };
        var keep = new Button { Content = Words.T("Keep it"), IsDefault = true, IsCancel = true };
        var dialog = new Window
        {
            Title = "RT Media Player",
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new(20),
                Spacing = 14,
                Children =
                {
                    new TextBlock
                    {
                        Text = Words.F("Delete the playlist {0}? Your music files stay where they are.", name),
                        TextWrapping = TextWrapping.Wrap,
                        MaxWidth = 420
                    },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Children = { delete, keep }
                    }
                }
            }
        };
        delete.Click += (_, _) => dialog.Close(true);
        keep.Click += (_, _) => dialog.Close(false);
        return await dialog.ShowDialog<bool>(this);
    }
}
