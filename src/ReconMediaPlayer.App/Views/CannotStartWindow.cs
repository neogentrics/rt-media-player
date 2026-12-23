using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using LibVLCSharp.Shared;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.Views;

/// <summary>Shown instead of the player when it can't run here: what is wrong and what to do.</summary>
public sealed class CannotStartWindow : Window
{
    public CannotStartWindow(string language, string problem, string? advice = null)
    {
        Words.Use(language);
        Title = "RT Media Player";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var close = new Button { Content = Words.T("Close"), HorizontalAlignment = HorizontalAlignment.Right, IsDefault = true, IsCancel = true };
        close.Click += (_, _) => Close();
        var panel = new StackPanel { Margin = new Thickness(24), Spacing = 14 };
        panel.Children.Add(new TextBlock { Text = Words.T(problem), FontSize = 18, TextWrapping = TextWrapping.Wrap });
        if (advice is not null) panel.Children.Add(new SelectableTextBlock { Text = Words.T(advice), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(close);
        Content = panel;
    }

    public const string NoEngine = "RT Media Player couldn't start its player engine.";

    public const string NoEngineAdvice = "Download the latest version from https://github.com/neogentrics/rt-media-player/releases and install it again.";

    /// <summary>True for the errors the engine gives when its libraries aren't there.</summary>
    public static bool IsMissingEngine(Exception e) =>
        e is DllNotFoundException or VLCException || (e.InnerException is { } inner && IsMissingEngine(inner));
}
