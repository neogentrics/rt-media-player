using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using ReconMediaPlayer.Core.Help;

namespace ReconMediaPlayer.App.Views;

/// <summary>
/// What changed, shown the first time the app opens after an update and from Help or About:
/// each version's few plain points, every change on one press, a button for the notes online,
/// and Close (or Esc). The same as the window of the other Recon Towers apps.
/// </summary>
public partial class WhatsNewWindow : Window
{
    private readonly List<Control> _folded = [];
    private bool _all;

    public WhatsNewWindow() => InitializeComponent();

    public WhatsNewWindow(IReadOnlyList<ReleaseEntry> entries, string version, IBrush head, IBrush onHead) : this()
    {
        Localizer.Follow(this);
        Head.Background = head;
        TextElement.SetForeground(Head, onHead);
        Heading.Text = Words.F("What's new in {0}", $"RT Media Player {version}".TrimEnd());

        if (entries.Count == 0) Notes.Children.Add(Text(Words.T("No release notes came with this copy of the app.")));
        foreach (var entry in entries) Notes.Children.Add(Section(entry));
        // With nothing to fold away the button has nothing to do.
        MoreButton.IsVisible = _folded.Count > 0;
        Say();

        MoreButton.Click += (_, _) =>
        {
            _all = !_all;
            Say();
        };
        OnlineButton.Click += async (_, _) =>
        {
            if (Launcher is { } launcher) await launcher.LaunchUriAsync(new Uri(AppInfo.ReleaseNotes(version)));
        };
        CloseButton.Click += (_, _) => Close();
        Opened += (_, _) => Body.Focus();
    }

    private void Say()
    {
        MoreButton.Content = Words.T(_all ? "Show the short list" : "Show every change");
        foreach (var control in _folded) control.IsVisible = _all;
    }

    private StackPanel Section(ReleaseEntry entry)
    {
        var section = new StackPanel { Spacing = 10 };
        section.Children.Add(Text(Words.F("Version {0}", entry.Version), 19, FontWeight.SemiBold));
        foreach (var point in entry.Points)
        {
            var card = new StackPanel { Spacing = 2 };
            if (point.Title.Length > 0) card.Children.Add(Text(point.Title, 16, FontWeight.SemiBold));
            card.Children.Add(Text(point.Text));
            section.Children.Add(new Border
            {
                Child = card,
                Padding = new(14, 9, 14, 11),
                BorderThickness = new(5, 1, 1, 1),
                BorderBrush = Head.Background,
                CornerRadius = new(6)
            });
        }

        var full = new StackPanel { Spacing = 8 };
        foreach (var block in entry.Blocks)
        {
            if (block.Items.Count == 0)
                full.Children.Add(Rich(block.Parts, block.Type == "p" ? FontWeight.Normal : FontWeight.SemiBold));
            var number = 1;
            foreach (var item in block.Items)
            {
                var row = new Grid { ColumnDefinitions = new("22,*") };
                row.Children.Add(Text(block.Type == "ol" ? $"{number++}." : "•"));
                var words = Rich(item, FontWeight.Normal);
                Grid.SetColumn(words, 1);
                row.Children.Add(words);
                full.Children.Add(row);
            }
        }

        section.Children.Add(full);
        // A version without the short list shows its notes as they are.
        if (entry.Points.Count > 0) _folded.Add(full);
        return section;
    }

    private static TextBlock Text(string words, double size = 14, FontWeight weight = FontWeight.Normal) =>
        new() { Text = words, FontSize = size, FontWeight = weight, TextWrapping = TextWrapping.Wrap };

    private static TextBlock Rich(IReadOnlyList<NotePart> parts, FontWeight weight)
    {
        var block = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14, FontWeight = weight };
        block.Inlines = [];
        foreach (var part in parts)
        {
            var run = new Run(part.Words);
            if (part.Kind == "strong") run.FontWeight = FontWeight.SemiBold;
            if (part.Kind == "em") run.FontStyle = FontStyle.Italic;
            if (part.Kind == "code") run.FontFamily = new FontFamily("Consolas, Menlo, monospace");
            block.Inlines.Add(run);
        }

        return block;
    }

    /// <summary>The words on show, for checks.</summary>
    public string Shown => string.Join('\n', Visible(Notes));

    private static IEnumerable<string> Visible(Control control)
    {
        if (!control.IsVisible) return [];
        return control switch
        {
            TextBlock { Inlines: { Count: > 0 } inlines } => [string.Concat(inlines.OfType<Run>().Select(r => r.Text))],
            TextBlock text => [text.Text ?? ""],
            Border { Child: { } child } => Visible(child),
            Panel panel => panel.Children.SelectMany(Visible),
            _ => []
        };
    }
}
