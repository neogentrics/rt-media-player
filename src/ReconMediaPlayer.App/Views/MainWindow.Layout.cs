using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App.Views;

// The three layouts. There is one set of controls and it is only ever moved about, never made
// again, so changing layout doesn't touch what is playing.
//
//   Library  a side bar, what is playing across the top, the playlist as a table under it
//   Classic  the screen with the playlist beside it
//   Compact  a small upright player
//
// Full screen is the same for all of them.
public partial class MainWindow
{
    private const double WideMinWidth = 900, WideMinHeight = 480, CompactMinWidth = 460, CompactMinHeight = 540;

    // Library: "Playlist" was picked in the side bar.
    private bool _listOnly;
    private bool _sizedCompact;
    private bool _maximizedBeforeCompact;
    private bool _coverFollowsStage = true;
    // A short window gets a shorter top to the Library, so the table keeps its rows.
    private bool _short;

    public PlayerLayout CurrentLayout => (PlayerLayout)Math.Max(0, Model.LayoutIndex);

    private void SetUpLayout()
    {
        HomeButton.Click += (_, _) => ShowPage(LibraryPageKind.Home);
        MusicButton.Click += (_, _) => ShowPage(LibraryPageKind.Music);
        VideosButton.Click += (_, _) => ShowPage(LibraryPageKind.Videos);
        PlaylistsButton.Click += (_, _) => ShowPage(LibraryPageKind.Playlists);
        NowButton.Click += (_, _) => ShowLibraryView(listOnly: false);
        PlaylistViewButton.Click += (_, _) => ShowLibraryView(listOnly: true);
        HeaderAddButton.Click += AddFiles;
        HeaderSaveButton.Click += SaveQueue;
        // The cover gives way to the title in a small window.
        Stage.SizeChanged += (_, _) => SizeCover();
        Root.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Height < 560 == _short) return;
            _short = !_short;
            if (_skin is not null) ApplyLayout();
        };
    }

    /// <summary>Goes to a library page, changing to the Library layout if need be.</summary>
    public void ShowPage(LibraryPageKind page)
    {
        if (IsFullScreen) ToggleFullScreen();
        Model.LayoutIndex = (int)PlayerLayout.Library;
        _listOnly = false;
        Model.Library.Search = "";
        Model.Library.Page = page;
        ApplyLayout();
    }

    // Back from the library to the player.
    private void LeavePage() => Model.Library.Page = LibraryPageKind.None;

    private void ShowLibraryView(bool listOnly)
    {
        LeavePage();
        _listOnly = listOnly;
        ApplyLayout();
    }

    private void LayoutFollows(string? changed)
    {
        switch (changed)
        {
            case nameof(MainViewModel.LayoutIndex):
                _listOnly = false;
                if (CurrentLayout != PlayerLayout.Library) LeavePage();
                if (_skin is null) return; // still starting: sized and arranged afterwards
                ChangeSize();
                break;
            case nameof(MainViewModel.ShowQueue):
                // In the Library, asking for the playlist (Q) goes to its page, so the side bar
                // shows where one is.
                _listOnly = _skin is not null && CurrentLayout == PlayerLayout.Library && Model.ShowQueue;
                if (_skin is not null) LeavePage();
                break;
            // A picture, a question or a message is on the screen, so the screen has to be seen.
            case nameof(MainViewModel.HasPicture):
                if (Model.HasPicture)
                {
                    _listOnly = false;
                    LeavePage(); // a video that starts is watched
                }
                break;
            case nameof(MainViewModel.Question):
            case nameof(MainViewModel.Message):
                if (Model.Question.Length == 0 && Model.Message.Length == 0) return;
                _listOnly = false;
                LeavePage();
                break;
            case nameof(MainViewModel.Cover):
                break; // the words move over to make room for it, or back
            case nameof(MainViewModel.HasBook):
            case nameof(MainViewModel.ShowChapters):
                break; // the queue's headings and buttons give way to the chapters
            default:
                return;
        }
        if (_skin is not null) ApplyLayout();
    }

    private void ApplyLayout()
    {
        var full = IsFullScreen;
        var layout = full ? PlayerLayout.Classic : CurrentLayout;
        var library = layout == PlayerLayout.Library;
        var compact = layout == PlayerLayout.Compact;
        // A narrow window keeps the gear alone; its tip still names it.
        PreferencesWord.IsVisible = !compact;
        var picture = Model.HasPicture;
        var listOnly = library && _listOnly;
        var page = library && Model.Library.Page != LibraryPageKind.None;
        // Library: what is playing sits across the top, the table under it. A video takes it all.
        var header = library && !listOnly && Model.ShowQueue && !picture;
        var list = !full && (library ? header || listOnly : Model.ShowQueue);
        // The cover with the words beside it, rather than under it.
        var strip = header || compact && !picture;

        Root.RowDefinitions = new RowDefinitions(
            header ? "Auto,Auto,*,Auto"
            : !compact ? "Auto,*,0,Auto"
            : !list ? "Auto,*,Auto,0"
            : picture ? "Auto,3*,Auto,2*"
            : "Auto,Auto,Auto,*");

        TopBar.IsVisible = !full;
        SideBar.IsVisible = library;
        NowButton.Classes.Set("on", !listOnly && !page);
        PlaylistViewButton.Classes.Set("on", listOnly && !page);
        HomeButton.Classes.Set("on", page && Model.Library.Page == LibraryPageKind.Home);
        MusicButton.Classes.Set("on", page && Model.Library.Page == LibraryPageKind.Music);
        VideosButton.Classes.Set("on", page && Model.Library.Page == LibraryPageKind.Videos);
        PlaylistsButton.Classes.Set("on", page && Model.Library.Page == LibraryPageKind.Playlists);
        LibraryPages.IsVisible = page;
        MarkDriveButtons();

        ScreenFrame.IsVisible = !listOnly && !page;
        if (full) Place(ScreenFrame, 0, 0, 4, 3);
        else if (compact) Place(ScreenFrame, 1, 0, 1, 3);
        else if (library) Place(ScreenFrame, 1, 1, header ? 1 : 2, 2);
        else Place(ScreenFrame, 1, 1, 2, 1);
        ScreenFrame.Height = header ? _short ? 156 : 224 : compact && !picture && list ? 190 : double.NaN;
        ScreenFrame.Margin = full ? default : header ? new Thickness(10, 10, 10, 6) : new Thickness(10);
        ScreenFrame.CornerRadius = ScreenClip.CornerRadius = Recess.CornerRadius = new CornerRadius(full ? 0 : 14);
        Recess.IsVisible = !full;

        QueuePanel.IsVisible = list && !page;
        if (compact) Place(QueuePanel, 3, 0, 1, 3);
        else if (library) Place(QueuePanel, header ? 2 : 1, 1, header ? 1 : 2, 2);
        else Place(QueuePanel, 1, 2, 2, 1);
        QueuePanel.Width = layout == PlayerLayout.Classic ? 290 : double.NaN;
        QueuePanel.Margin = compact ? new Thickness(10) : default;
        var round = _skin?.Corners.Bar ?? 0; // the look's corners
        QueuePanel.CornerRadius = new CornerRadius(compact ? Math.Max(10, round) : round);
        QueueGrain.CornerRadius = QueueSheen.CornerRadius = QueuePanel.CornerRadius;
        QueuePanel.Padding = compact ? new Thickness(0, 6) : default;
        var chapters = Model.ShowChapters;
        // The tabs name the two, so the heading doesn't say it again.
        ListTitle.IsVisible = !compact && !header && !Model.HasBook;
        ColumnHeads.IsVisible = library && !chapters;
        ListActions.IsVisible = (layout == PlayerLayout.Classic || listOnly) && !chapters;
        ListActions.MaxWidth = library ? 340 : double.PositiveInfinity;
        ListActions.HorizontalAlignment = library ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        var row = (IDataTemplate)this.FindResource(library ? "TableRow" : "ListRow")!;
        if (QueueList.ItemTemplate != row) QueueList.ItemTemplate = row;

        Place(Controls, compact ? 2 : 3, 0, 1, 3);
        Controls.VerticalAlignment = full ? VerticalAlignment.Bottom : VerticalAlignment.Stretch;
        ArrangeControls(layout);
        ArrangeNowPlaying(layout, strip, header);
        // In full screen the bar comes and goes, so the name stays on the page there.
        _barNamesIt = library && !header && !full;
        ShowStageName();

        // Compact is one body of brushed metal around its screen and list.
        Root.Background = compact && _depth is not null ? Brush(_depth.Menu) : null;
    }

    private void ArrangeControls(PlayerLayout layout)
    {
        var library = layout == PlayerLayout.Library;
        var compact = layout == PlayerLayout.Compact;
        ControlsGrid.ColumnDefinitions = new ColumnDefinitions(library ? "280,*,280" : compact ? "*,Auto,Auto,*" : "*,Auto,*");
        ControlsGrid.RowDefinitions = new RowDefinitions(compact ? "Auto,Auto,Auto" : "Auto,Auto");
        ControlsSheen.Padding = compact ? new Thickness(14, 6, 14, 12)
            : library ? new Thickness(18, 8, 18, 9)
            : new Thickness(18, 8, 18, 10);
        ControlsGrid.RowSpacing = 4;
        MiniInfo.IsVisible = library;
        LeftGroup.IsVisible = !library;
        LeftGroup.Margin = new Thickness(0, 0, compact ? 10 : 0, 0);

        if (library)
        {
            // The cover, the play controls and the speed and volume controls share one line, and the
            // seek bar runs under the play controls.
            Place(MiniInfo, 0, 0, 1, 1);
            Place(ButtonDock, 0, 1, 1, 1);
            Place(SeekRow, 1, 1, 1, 1);
            Place(Extras, 0, 2, 1, 1);
        }
        else if (compact)
        {
            Place(SeekRow, 0, 0, 1, 4);
            Place(ButtonDock, 1, 0, 1, 4);
            Place(LeftGroup, 2, 1, 1, 1);
            Place(Extras, 2, 2, 1, 1);
        }
        else
        {
            Place(SeekRow, 0, 0, 1, 3);
            Place(LeftGroup, 1, 0, 1, 1);
            Place(ButtonDock, 1, 1, 1, 1);
            Place(Extras, 1, 2, 1, 1);
        }
        Extras.VerticalAlignment = VerticalAlignment.Center;
    }

    private void ArrangeNowPlaying(PlayerLayout layout, bool strip, bool header)
    {
        var compact = layout == PlayerLayout.Compact;
        NowPanel.ColumnDefinitions = new ColumnDefinitions(strip ? "Auto,*" : "*");
        NowPanel.RowDefinitions = new RowDefinitions(strip ? "Auto" : "Auto,Auto");
        var low = header && _short;
        NowPanel.Margin = new Thickness(low ? 18 : strip && compact ? 16 : strip ? 22 : 24);
        Place(NowPlate, strip ? 0 : 1, strip ? 1 : 0, 1, 1);
        // No wider than its words, so the plate behind them covers no more of the drawing than it must.
        NowPlate.HorizontalAlignment = strip ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        // Without a cover there is no gap to leave for one.
        NowPlate.Margin = !strip ? new Thickness(0, 12, 0, 0) : new Thickness(Model.Cover is null ? 0 : compact ? 16 : 22, 0, 0, 0);
        NowPlate.VerticalAlignment = strip ? VerticalAlignment.Center : VerticalAlignment.Top;
        NowText.Spacing = compact ? 4 : 6;
        NowLabel.IsVisible = header && !low;
        HeaderButtons.IsVisible = header;
        BigClock.IsVisible = strip && compact;
        // The clock says it all, so the seek bar needn't say it again.
        PositionLabel.IsVisible = DurationLabel.IsVisible = !BigClock.IsVisible;

        var align = strip ? TextAlignment.Left : TextAlignment.Center;
        var wrap = strip ? TextWrapping.NoWrap : TextWrapping.Wrap;
        foreach (var text in new[] { TitleText, DetailsText })
        {
            text.TextAlignment = align;
            text.TextWrapping = wrap;
            text.TextTrimming = strip ? TextTrimming.CharacterEllipsis : TextTrimming.None;
        }
        TitleText.FontSize = low ? 24 : header ? 34 : strip ? 19 : 22;
        DetailsText.FontSize = strip && compact ? 13 : 14;

        _coverFollowsStage = !strip;
        if (strip) CoverImage.MaxWidth = CoverImage.MaxHeight = low ? 116 : compact ? 150 : 176;
        else SizeCover();
    }

    private void SizeCover()
    {
        if (!_coverFollowsStage) return;
        CoverImage.MaxWidth = 270;
        CoverImage.MaxHeight = Math.Clamp(Stage.Bounds.Height - 120, 0, 270);
    }

    private static void Place(Control control, int row, int column, int rows, int columns)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        Grid.SetRowSpan(control, rows);
        Grid.SetColumnSpan(control, columns);
    }

    // The size the current layout was last left at.
    private void RestoreSize()
    {
        var compact = _sizedCompact = CurrentLayout == PlayerLayout.Compact;
        MinWidth = compact ? CompactMinWidth : WideMinWidth;
        MinHeight = compact ? CompactMinHeight : WideMinHeight;
        var (width, height) = compact
            ? (_settings.CompactWidth, _settings.CompactHeight)
            : (_settings.Width, _settings.Height);
        var kept = width >= MinWidth && height >= MinHeight;
        Width = kept ? Math.Min(width, 10_000) : compact ? 560 : 1040;
        Height = kept ? Math.Min(height, 10_000) : 660;
    }

    private void KeepSize()
    {
        if (_sizedCompact) (_settings.CompactWidth, _settings.CompactHeight) = (Width, Height);
        else (_settings.Width, _settings.Height) = (Width, Height);
    }

    // Compact is a different shape of window; Library and Classic share one.
    private void ChangeSize()
    {
        var compact = CurrentLayout == PlayerLayout.Compact;
        if (compact == _sizedCompact) return;
        if (WindowState == WindowState.Normal) KeepSize();
        // A small player filling the screen would be no small player.
        if (compact) _maximizedBeforeCompact = WindowState == WindowState.Maximized;
        if (compact && _maximizedBeforeCompact) WindowState = WindowState.Normal;
        RestoreSize();
        if (!compact && _maximizedBeforeCompact) WindowState = WindowState.Maximized;
    }
}
