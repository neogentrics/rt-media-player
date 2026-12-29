using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ReconMediaPlayer.App.ViewModels;

namespace ReconMediaPlayer.App.Views;

public partial class MainWindow
{
    private VisualiserWindow? _visualiserWindow;
    private VisualFeed _visuals = null!;
    private bool _barNamesIt;

    public VisualiserWindow? OpenVisualiser => _visualiserWindow;

    /// <summary>The visualiser behind the title, while it is there.</summary>
    public VisualiserView? StageView => StageVisual.Child as VisualiserView;

    private void FollowStageVisual()
    {
        Model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.SoundToDraw) or nameof(MainViewModel.HasPicture)
                or nameof(MainViewModel.CalmVisuals) or nameof(MainViewModel.VisualsOnStage))
                ShowStageVisual();
            else if (e.PropertyName == nameof(MainViewModel.SpokenLine))
                ShowStageName();
        };
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty || e.Property == IsVisibleProperty) ShowStageVisual();
        };
    }

    // There only while it moves: taking it away also stops the second reading of the file.
    private void ShowStageVisual()
    {
        var on = Model is { VisualsOnStage: true, SoundToDraw: true, CalmVisuals: false, HasPicture: false }
            && IsVisible && WindowState != WindowState.Minimized;
        if (!on) StageVisual.Child = null;
        else if (StageVisual.Child is null)
            StageVisual.Child = new VisualiserView(_visuals, () => (VisualStyle)Model.VisualStyleIndex, () => Model.CalmVisuals,
                () => VisualColour) { Several = () => Model.VisualColourIndex != 1 };
        ShowStageName();
    }

    // Where the bar below already names the song, the drawing has the page to itself. Any words still
    // over it sit on a plate of the screen's own darkest colour, so the drawing never runs behind them.
    private void ShowStageName()
    {
        var view = StageView;
        NameBlock.IsVisible = view is null || !_barNamesIt;
        var plate = view is not null && (NameBlock.IsVisible || Model.SpokenLine.Length > 0);
        NowPlate.Background = !plate || _depth is null ? null : _depth.Flat ? Brushes.Black : Brush(_depth.ScreenEdge);
        NowPlate.Padding = plate ? new Thickness(16, 10) : default;
    }

    public void ShowVisualiser()
    {
        if (_visualiserWindow is not null)
        {
            _visualiserWindow.Activate();
            return;
        }
        var window = _visualiserWindow = new VisualiserWindow(Model, _visuals, () => VisualColour);
        window.Closed += (_, _) => _visualiserWindow = null;
        DressWindow(window, Skin);
        TakeKeys(window);
        window.Show((Window?)_skinWindow ?? this);
    }

    // The theme's accent, on the dark stage.
    private IBrush VisualColour => Brush(Skin.Accent);
}
