using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.Views;

/// <summary>Another app asked to link. Closing it any way but Link means no.</summary>
public sealed class LinkQuestionWindow : Window
{
    private readonly TaskCompletionSource<bool> _answer = new();

    public Task<bool> Answer => _answer.Task;

    public Button Yes { get; }

    public Button No { get; }

    /// <param name="name">What the app calls itself, already cleaned. Any program could give any name.</param>
    public LinkQuestionWindow(string name)
    {
        Title = Words.T("Linked Apps");
        Width = 440;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Yes = Named(Words.T("Link"));
        No = Named(Words.T("Don’t Link"));
        No.IsCancel = true;
        No.IsDefault = true;
        Yes.Click += (_, _) =>
        {
            _answer.TrySetResult(true);
            Close();
        };
        No.Click += (_, _) => Close();
        Closed += (_, _) => _answer.TrySetResult(false);
        Content = new StackPanel
        {
            Margin = new(20),
            Spacing = 12,
            Children =
            {
                Said(Words.F("Link {0} with RT Media Player?", name), FontWeight.SemiBold),
                Said(Words.F("{0} will be able to open documents here. It can’t read or change anything on its own.", name)),
                Said(Words.T("Only say yes if you’ve just asked it to link.")),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { Yes, No }
                }
            }
        };
        Opened += (_, _) => No.Focus();
    }

    private static TextBlock Said(string text, FontWeight weight = FontWeight.Normal) =>
        new() { Text = text, FontWeight = weight, TextWrapping = TextWrapping.Wrap };

    private static Button Named(string words)
    {
        var button = new Button { Content = words };
        AutomationProperties.SetName(button, words);
        return button;
    }
}
