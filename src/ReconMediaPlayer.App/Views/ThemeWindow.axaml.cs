using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.Styling;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.App.Views;

/// <summary>Colours, look and typeface, each chosen on its own and in force at once.</summary>
public partial class ThemeWindow : Window
{
    public ThemeWindow() => InitializeComponent();

    public ThemeWindow(MainViewModel model) : this()
    {
        DataContext = model;
        ListThemes(model);
        Localizer.Follow(this);
        CloseButton.Click += (_, _) => Close();
    }

    // One list for each of the shared headings; "Auto" sits at the top of the first.
    private void ListThemes(MainViewModel model)
    {
        var lists = new List<(ListBox List, List<ThemeChoice> Choices)>();
        var showing = false;
        foreach (var group in ReconThemes.Groups)
        {
            var first = lists.Count == 0;
            var choices = model.ThemeChoices
                .Where(c => ReconThemes.Find(c.Id) is { } theme ? theme.Group == group.Id : first).ToList();
            var list = new ListBox
            {
                ItemsSource = choices,
                ItemsPanel = (ITemplate<Panel?>)this.FindResource("Cards")!,
                ItemTemplate = (IDataTemplate)this.FindResource("ThemeCard")!,
                AutoScrollToSelectedItem = false
            };
            list.Classes.Add("cards");
            AutomationProperties.SetName(list, group.Label);
            list.SelectionChanged += (_, _) =>
            {
                if (!showing && list.SelectedItem is ThemeChoice chosen) model.SelectedTheme = chosen;
            };
            ThemeGroups.Children.Add(new TextBlock { Text = group.Label, FontSize = 12, FontWeight = FontWeight.SemiBold });
            ThemeGroups.Children.Add(list);
            lists.Add((list, choices));
        }

        void Show()
        {
            showing = true;
            foreach (var (list, choices) in lists) list.SelectedItem = choices.Contains(model.SelectedTheme) ? model.SelectedTheme : null;
            showing = false;
        }

        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.SelectedTheme)) Show();
        }

        model.PropertyChanged += Changed;
        Closed += (_, _) => model.PropertyChanged -= Changed;
        Show();
    }
}
