using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ReconMediaPlayer.Core.Help;

namespace ReconMediaPlayer.App.Views;

/// <summary>
/// The Help Center: a home page with the tutorial, quick links and common questions, then
/// numbered guides that can be searched. A guide can have a button that jumps straight to the
/// thing it explains.
/// </summary>
public partial class HelpWindow : Window
{
    private readonly IReadOnlyList<Guide> _guides;
    private readonly Action<string> _do;

    public HelpWindow() : this([], _ => { })
    {
    }

    /// <param name="doAction">Runs what a button in a guide names: "settings", "tutorial" and so on.</param>
    public HelpWindow(IReadOnlyList<Guide> guides, Action<string> doAction)
    {
        InitializeComponent();
        Localizer.Follow(this);
        _guides = guides;
        _do = doAction;
        GuideList.SelectionChanged += (_, _) =>
        {
            if (GuideList.SelectedItem is Guide guide) Show(guide);
        };
        // Not TextChanged: that arrives later, and a search should show its result at once.
        SearchBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty) Filter();
        };
        Filter();
    }

    public IReadOnlyList<Guide> Listed => GuideList.ItemsSource as IReadOnlyList<Guide> ?? [];

    public void Search(string words) => SearchBox.Text = words;

    private void Filter()
    {
        var words = (SearchBox.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var shown = _guides.Where(g => g.Matches(words)).ToList();
        GuideList.ItemsSource = shown;
        if (shown.Count > 0) GuideList.SelectedIndex = 0;
        else
        {
            Page.Children.Clear();
            Page.Children.Add(new TextBlock { Text = Words.T("No guide has all those words."), TextWrapping = TextWrapping.Wrap });
        }
    }

    /// <summary>The page being read, as plain text, for tests.</summary>
    public IEnumerable<string> PageText => Page.Children.OfType<TextBlock>().Select(t => t.Text ?? "")
        .Concat(Page.Children.OfType<Button>().Select(b => b.Content?.ToString() ?? ""));

    private void Show(Guide guide)
    {
        Page.Children.Clear();
        foreach (var block in guide.Blocks)
        {
            switch (block.Kind)
            {
                case HelpKind.Title:
                    Page.Children.Add(new TextBlock { Text = block.Text, FontSize = 26, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
                    break;
                case HelpKind.Heading:
                    Page.Children.Add(new Separator { Margin = new(0, 8, 0, 0), Background = new SolidColorBrush(Color.Parse("#77808080")) });
                    Page.Children.Add(new TextBlock { Text = block.Text, FontSize = 17, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
                    break;
                case HelpKind.Bullet:
                    Page.Children.Add(new TextBlock { Text = "•  " + block.Text, TextWrapping = TextWrapping.Wrap, Margin = new(12, 0, 0, 0) });
                    break;
                case HelpKind.Code:
                    // Selectable, so an example can be copied out.
                    Page.Children.Add(new SelectableTextBlock
                    {
                        Text = block.Text,
                        FontFamily = new FontFamily("Consolas, Menlo, monospace"),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new(12, 0, 0, 0)
                    });
                    break;
                case HelpKind.Button:
                    var button = new Button { Content = block.Text, HorizontalAlignment = HorizontalAlignment.Left };
                    Avalonia.Automation.AutomationProperties.SetName(button, block.Text);
                    var action = block.Action;
                    button.Click += (_, _) =>
                    {
                        if (action is not null) _do(action);
                    };
                    Page.Children.Add(button);
                    break;
                default:
                    Page.Children.Add(new TextBlock { Text = block.Text, TextWrapping = TextWrapping.Wrap });
                    break;
            }
        }
    }
}
