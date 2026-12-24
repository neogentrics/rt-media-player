using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.App.Views;

public partial class MainWindow
{
    /// <summary>
    /// The buttons every Recon app colours alike. Each takes its colours as its own, over the
    /// look's; High Contrast keeps the player buttons as it draws them.
    /// </summary>
    private void DressShared(SharedSet shared, double radius)
    {
        foreach (var button in new[] { ThemeButton, PreferencesButton })
        {
            var grey = shared.Grey;
            button.CornerRadius = new CornerRadius(radius);
            button.BorderThickness = new Thickness(1);
            button.Background = Brush(grey.Fill);
            button.Foreground = Brush(grey.Ink);
            button.BorderBrush = Brush(grey.Line);
            button.Resources["ButtonBackground"] = button.Background;
            button.Resources["ButtonForeground"] = button.Foreground;
            button.Resources["ButtonBorderBrush"] = button.BorderBrush;
            button.Resources["ButtonBackgroundPointerOver"] = button.Resources["ButtonBackgroundPressed"] = Brush(grey.Hover);
            button.Resources["ButtonForegroundPointerOver"] = button.Resources["ButtonForegroundPressed"] = Brush(grey.Ink);
            button.Resources["ButtonBorderBrushPointerOver"] = button.Resources["ButtonBorderBrushPressed"] = button.BorderBrush;
        }

        Resources["CloseHover"] = Brush(shared.CloseGlow);
        PlayButton.Resources.Clear();
        PauseButton.Resources.Clear();
        StopButton.Resources.Clear();
        if (shared.Flat) return;

        Orb(PlayButton, "Orb", shared.Play);
        Orb(PauseButton, "OrbPlaying", shared.Pause);
        var stop = shared.Stop;
        StopButton.Resources["RoundPlate"] = StopButton.Resources["RoundCentre"] = Brush(stop.Fill);
        StopButton.Resources["RoundMark"] = Brush(stop.Ink);
        StopButton.Resources["RoundRim"] = StopButton.Resources["HoverRing"] = Brush(stop.Line);

        static void Orb(Button button, string face, SharedColour colour)
        {
            button.Resources[face + "Fill"] = Brush(colour.Fill);
            button.Resources[face + "Centre"] = Brush(colour.Fill);
            button.Resources[face + "Mark"] = Brush(colour.Ink);
            button.Resources["HoverRing"] = Brush(colour.Line);
        }
    }
}
