using Avalonia.Controls;
using Avalonia.Media;

namespace ReconMediaPlayer.App.Views;

public partial class MainWindow
{
    private VisualiserWindow? _visualiserWindow;
    private VisualFeed _visuals = null!;

    public VisualiserWindow? OpenVisualiser => _visualiserWindow;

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
        window.Show((Window?)_skinWindow ?? this);
    }

    // The theme's accent, on the dark stage.
    private IBrush VisualColour => Brush(Skin.Accent);
}
