using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using LibVLCSharp.Shared;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.Views;

/// <summary>Shown instead of the player when a Mac or Linux computer has no VLC to play with.</summary>
public sealed class NeedsVlcWindow : Window
{
    public NeedsVlcWindow(string language)
    {
        Words.Use(language);
        Title = "RT Media Player";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var close = new Button { Content = Words.T("Close"), HorizontalAlignment = HorizontalAlignment.Right, IsDefault = true, IsCancel = true };
        close.Click += (_, _) => Close();
        Content = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 14,
            Children =
            {
                new TextBlock { Text = Words.T("RT Media Player needs VLC to play anything."), FontSize = 18, TextWrapping = TextWrapping.Wrap },
                new SelectableTextBlock { Text = How(OperatingSystem.IsMacOS()), TextWrapping = TextWrapping.Wrap },
                close,
            },
        };
    }

    public static string How(bool mac) => mac
        ? Words.T("Install VLC from videolan.org into Applications, then open RT Media Player again.")
        : Words.T("Install VLC with your package manager (on Ubuntu or Debian: sudo apt install vlc), then open RT Media Player again.");

    /// <summary>True for the errors the engine gives when its libraries aren't there.</summary>
    public static bool IsMissingVlc(Exception e) =>
        e is DllNotFoundException or VLCException || (e.InnerException is { } inner && IsMissingVlc(inner));
}
