using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ReconMediaPlayer.App.Updates;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App.Views;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _hideControls = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly PlayerEngine _engine;
    private WindowState _before = WindowState.Normal;
    private readonly DispatcherTimer _keep = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly SessionStore? _store;
    private readonly Settings _settings;

    public MainViewModel Model { get; }

    public MainWindow() : this(new PlayerEngine())
    {
    }

    /// <param name="store">Where the last run is kept. None: nothing is remembered.</param>
    /// <param name="restoreQueue">False when the app was started to open something else.</param>
    public MainWindow(PlayerEngine engine, SessionStore? store = null, bool restoreQueue = true, IUpdater? updater = null)
    {
        InitializeComponent();
        Localizer.Follow(this);
        _engine = engine;
        _visuals = new VisualFeed(engine);
        Model = new MainViewModel(engine, store?.Folder) { Updater = updater };
        DataContext = Model;
        FollowStageVisual();

        Video.Attach(engine);
        Video.FrameShown += () => Model.HasPicture = true;
        Model.PropertyChanged += OnModelChanged;

        AddFilesButton.Click += AddFiles;
        SaveButton.Click += SaveQueue;
        RemoveButton.Click += (_, _) => RemoveSelected();
        RepeatButton.Click += (_, _) => Model.ChangeRepeat();
        QueueList.DoubleTapped += (_, e) =>
        {
            if ((e.Source as Control)?.DataContext is QueueItem item) Model.PlayChosen(item);
        };
        // Before the list handles the arrows itself.
        QueueList.AddHandler(KeyDownEvent, OnQueueKey, RoutingStrategies.Tunnel);
        var tracks = (Flyout)TracksButton.Flyout!;
        tracks.Opening += (_, _) => Model.RefreshTracks();
        var load = ((Panel)tracks.Content!).Children.OfType<Button>().Single();
        load.Click += async (_, _) =>
        {
            tracks.Hide();
            await PickSubtitles();
        };
        FullScreenButton.Click += (_, _) => ToggleFullScreen();
        Stage.DoubleTapped += (_, _) => ToggleFullScreen();
        AddHandler(DragDrop.DropEvent, OnDrop);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None);

        PointerMoved += (_, _) => ShowControls();
        _hideControls.Tick += (_, _) =>
        {
            if (!IsFullScreen || Controls.IsPointerOver || TracksButton.Flyout!.IsOpen || !Model.IsPlaying) return;
            Controls.IsVisible = false;
            _hideControls.Stop();
        };
        SetUpLayout();
        SetUpLibrary();
        SetUpDiscs();
        SetUpKeys();
        SetUpMenus(); // after the commands they show
        SetUpHelp();
        SetUpSaving(); // after the tutorial's practice sound is taken out, before the run is kept
        SetUpSkins(store?.Folder); // before the saved choice comes back
        _store = store;
        var fresh = store is { Exists: false };
        _settings = store?.Load() ?? new Settings();
        if (store is null) RestoreSize();
        if (store is not null)
        {
            Restore(restoreQueue);
            // Often, not only on closing, so a crash or a power cut loses little.
            _keep.Tick += (_, _) => Keep();
            _keep.Start();
            Closing += (_, _) => Keep();
        }
        ThemeButton.Click += (_, _) => ShowTheme();
        PreferencesButton.Click += (_, _) => ShowSettings();
        SetUpTheme(); // after the saved choice is back
        SetUpUpdates();
        SetUpWhatsNew(fresh);
        Opened += (_, _) =>
        {
            if (!_skinsReady) Dispatcher.UIThread.Post(ShowSkinAtStart);
        };
        // Looks for new and changed files once the window is up.
        Opened += async (_, _) => await Model.Library.Scan();
        Closed += (_, _) =>
        {
            CloseSkinWindow();
            _visuals.Dispose();
            Model.Library.Close();
            Model.Close();
            _keep.Stop();
            _hideControls.Stop();
            _engine.Dispose();
        };
    }

    public bool IsFullScreen => WindowState == WindowState.FullScreen;

    private void Restore(bool queue)
    {
        Model.Restore(_settings, queue);
        RestoreSize(); // the layout says which size
        if (_settings.Maximized) WindowState = WindowState.Maximized;
        // A size from a bigger screen is brought back inside this one.
        Opened += (_, _) =>
        {
            if (WindowState != WindowState.Normal || Screens.ScreenFromWindow(this) is not { } screen) return;
            var room = screen.WorkingArea.Size.ToSize(screen.Scaling);
            if (Width > room.Width) Width = room.Width;
            if (Height > room.Height) Height = room.Height;
        };
    }

    private void Keep()
    {
        var state = IsFullScreen ? _before : WindowState;
        if (state != WindowState.Minimized) _settings.Maximized = state == WindowState.Maximized;
        // The size to go back to is the one the window has when it is neither.
        if (WindowState == WindowState.Normal) KeepSize();
        Model.Keep(_settings);
        _store!.Save(_settings);
    }

    public void ToggleFullScreen()
    {
        var enter = !IsFullScreen;
        if (enter) _before = WindowState;
        WindowState = enter ? WindowState.FullScreen : _before;

        PlaceUpdateCard();
        ApplyLayout();
        ShowControls();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsFullScreen)
        {
            ToggleFullScreen();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Model.ShowUpdateCard)
        {
            Model.LaterCommand.Execute(null);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private void ShowControls()
    {
        Controls.IsVisible = true;
        _hideControls.Stop();
        if (IsFullScreen) _hideControls.Start();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.HasPicture))
        {
            if (!Model.HasPicture) Video.Clear();
            PaintStage();
        }
        LayoutFollows(e.PropertyName);
        SkinFollows(e.PropertyName);
        if (e.PropertyName == nameof(MainViewModel.ShowAddress))
            Dispatcher.UIThread.Post(() => { if (Model.ShowAddress) AddressBox.Focus(); else Stage.Focus(); });
        if (e.PropertyName == nameof(MainViewModel.ShowUpdateCard)) PlaceUpdateCard();
        if (e.PropertyName is nameof(MainViewModel.SelectedTheme) or nameof(MainViewModel.ThemeModeIndex) or nameof(MainViewModel.LookIndex)
            or nameof(MainViewModel.CalmVisuals) or nameof(MainViewModel.ColourSafe) && _skin is not null)
            ApplyTheme();
        if (e.PropertyName == nameof(MainViewModel.TypefaceIndex)) ApplyTypeface();
        if (e.PropertyName == nameof(MainViewModel.Title)) Title = $"{Model.Title} - RT Media Player";
    }

    private async void OpenFiles(object? sender, RoutedEventArgs e) => OpenItems(await PickFiles(Words.T("Open")));

    private async void OpenFolder(object? sender, RoutedEventArgs e) => OpenItems(await PickFolder(Words.T("Open folder")));

    private async void AddFiles(object? sender, RoutedEventArgs e) => AddItems(await PickFiles(Words.T("Add to the playlist")));

    private async void AddFolder(object? sender, RoutedEventArgs e) => AddItems(await PickFolder(Words.T("Add a folder to the playlist")));

    private async void SaveQueue(object? sender, RoutedEventArgs e)
    {
        if (Model.Queue.Items.Count == 0) return;
        if (await PickPlaylistPath() is { } path) Model.Save(path);
    }

    private async Task PickSubtitles()
    {
        var picked = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Words.T("Load subtitles"),
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType(Words.T("Subtitles")) { Patterns = SubtitleFiles.Extensions.Select(x => "*" + x).ToList() },
                FilePickerFileTypes.All
            ]
        });
        var paths = LocalPaths(picked);
        if (paths.Count > 0) Model.AddSubtitles(paths);
    }

    private Task<IReadOnlyList<IStorageFile>> PickFiles(string title) =>
        StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType(Words.T("Sound, video and playlists"))
                {
                    Patterns = MediaFiles.Extensions.Concat(M3u.Extensions).Append(CueSheet.Extension).Select(x => "*" + x).ToList()
                },
                FilePickerFileTypes.All
            ]
        });

    private Task<IReadOnlyList<IStorageFolder>> PickFolder(string title) =>
        StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });

    // Dropped on the queue adds to it; dropped anywhere else plays at once.
    private void OnDrop(object? sender, DragEventArgs e)
    {
        var items = e.DataTransfer.TryGetFiles() ?? [];
        var onQueue = e.Source is Visual source && (source == QueuePanel || QueuePanel.IsVisualAncestorOf(source));
        if (onQueue) AddItems(items);
        else OpenItems(items);
    }

    private void OpenItems(IEnumerable<IStorageItem> items)
    {
        var paths = LocalPaths(items);
        if (paths.Count > 0) Model.Open(paths);
    }

    private void AddItems(IEnumerable<IStorageItem> items)
    {
        var paths = LocalPaths(items);
        if (paths.Count > 0) Model.Add(paths);
    }

    private static List<string> LocalPaths(IEnumerable<IStorageItem> items) =>
        items.Select(i => i.TryGetLocalPath()).OfType<string>().ToList();

    private List<QueueItem> Selected() =>
        Model.Queue.Items.Where(i => QueueList.SelectedItems!.Contains(i)).ToList();

    private void RemoveSelected()
    {
        var selected = Selected();
        if (selected.Count > 0) Model.Remove(selected);
    }

    private void MoveSelected(int by)
    {
        var selected = Selected();
        if (selected.Count == 0) return;
        // A block already against the end stays as it is.
        var edge = by < 0 ? 0 : Model.Queue.Items.Count - 1;
        if (selected.Contains(Model.Queue.Items[edge])) return;
        if (by > 0) selected.Reverse();
        foreach (var item in selected) Model.Queue.Move(item, by);
        QueueList.SelectedItems!.Clear();
        foreach (var item in selected) QueueList.SelectedItems.Add(item);
    }

    private void OnQueueKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete) RemoveSelected();
        else if (e.Key == Key.Enter && QueueList.SelectedItem is QueueItem item) Model.PlayChosen(item);
        else if (e.Key == Key.Up && e.KeyModifiers == KeyModifiers.Alt) MoveSelected(-1);
        else if (e.Key == Key.Down && e.KeyModifiers == KeyModifiers.Alt) MoveSelected(1);
        else return;
        e.Handled = true;
    }
}
