using Avalonia;
using Avalonia.Controls;

namespace ReconMediaPlayer.App.Views;

/// <summary>
/// Preferences, About, Theme, Help and What's new take their size from the player's window, so they
/// match each other and grow with it when it is maximised or full screen.
/// </summary>
internal static class PopupFit
{
    private const double Share = 0.85, LeastWidth = 640, LeastHeight = 520;

    public static void Follow(Window popup, Window owner)
    {
        void Fit()
        {
            var size = owner.ClientSize;
            var width = Math.Max(size.Width * Share, LeastWidth);
            var height = Math.Max(size.Height * Share, LeastHeight);
            // Never larger than the screen it is on.
            if (owner.Screens.ScreenFromWindow(owner) is { } screen)
            {
                width = Math.Min(width, screen.WorkingArea.Width / screen.Scaling);
                height = Math.Min(height, screen.WorkingArea.Height / screen.Scaling - 40);
            }
            popup.Width = width;
            popup.Height = height;
            if (popup.IsVisible)
                popup.Position = owner.Position + new PixelPoint((int)((size.Width - width) / 2 * owner.RenderScaling),
                    (int)(Math.Max(0, (size.Height - height) / 2) * owner.RenderScaling));
        }

        Fit();
        void Again(object? sender, SizeChangedEventArgs e) => Fit();
        owner.SizeChanged += Again;
        popup.Closed += (_, _) => owner.SizeChanged -= Again;
    }
}
