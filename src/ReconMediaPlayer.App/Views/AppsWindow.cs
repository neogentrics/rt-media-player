using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.Views;

/// <summary>
/// The Recon Towers apps panel, the same in every app: which are on this computer, whether each
/// is linked, and the one thing to do about it. The words are shared (docs/app-suite.md in RT
/// Markdown Reader).
/// </summary>
public sealed class AppsWindow : Window
{
    public const string Get = "Get it", OpenIt = "Open", LinkIt = "Link", UnlinkIt = "Unlink";

    private readonly Func<AppRow, string, Task> _act;
    private readonly Action _turnOn;
    private readonly StackPanel _rows = new() { Spacing = 14, Margin = new(0, 0, 12, 0) };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };

    public AppsWindow(Func<AppRow, string, Task> act, Action refresh, Action turnOn)
    {
        (_act, _turnOn) = (act, turnOn);
        Title = Words.T("Recon Towers apps");
        Width = 520;
        Height = 560;
        MinWidth = 380;
        MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        AutomationProperties.SetLiveSetting(_message, AutomationLiveSetting.Polite);

        var again = Named(Words.T("Refresh"));
        again.Click += (_, _) => refresh();
        var close = Named(Words.T("Close"));
        close.IsCancel = true;
        close.Click += (_, _) => Close();
        var bottom = new StackPanel
        {
            Spacing = 8,
            Margin = new(0, 10, 0, 0),
            Children =
            {
                _message,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { again, close }
                }
            }
        };
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel
        {
            Margin = new(20, 16),
            Children = { bottom, new ScrollViewer { Content = _rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled } }
        };
    }

    /// <param name="lasting">False where links are forgotten as the app closes.</param>
    public void Fill(IReadOnlyList<AppRow> apps, bool on, bool lasting)
    {
        _rows.Children.Clear();
        if (!on)
        {
            var turnOn = Named(Words.T("Turn on App Link"));
            turnOn.Click += (_, _) => _turnOn();
            _rows.Children.Add(new StackPanel { Spacing = 8, Children = { Said(Words.T("App Link is off.")), turnOn } });
        }
        else if (!lasting)
        {
            _rows.Children.Add(Said(Words.T("This computer has no safe place to keep links, so they last until the app closes.")));
        }
        foreach (var app in apps) _rows.Children.Add(Row(app, on));
    }

    public void Say(string message)
    {
        _message.Text = message;
        _message.IsVisible = message.Length > 0;
    }

    private Grid Row(AppRow app, bool on)
    {
        var words = new StackPanel { Spacing = 2 };
        words.Children.Add(Said(app.Name, FontWeight.SemiBold));
        if (app.About.Length > 0) words.Children.Add(Said(Words.T(app.About), size: 12));
        words.Children.Add(Said(Words.T(app.State switch
        {
            AppState.Linked => "Linked",
            AppState.Found => "Found, not linked",
            AppState.Installed => "Installed, not running",
            _ => "Not installed"
        })));
        if (app.NeedsUpdate) words.Children.Add(Said(Words.T("Needs an update to link")));
        if (app.Line.Length > 0) words.Children.Add(Said(app.Line, size: 12));

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        switch (app.State)
        {
            case AppState.Linked:
                if (app.Launch is not null) buttons.Children.Add(Does(app, OpenIt));
                buttons.Children.Add(Does(app, UnlinkIt));
                break;
            case AppState.Found:
                if (!app.NeedsUpdate) buttons.Children.Add(Does(app, LinkIt));
                break;
            case AppState.Installed:
                buttons.Children.Add(Does(app, OpenIt));
                break;
            default:
                // Nothing to link or open while it is not here; off or on, it can be fetched.
                if (app.Page is not null) buttons.Children.Add(Does(app, Get));
                break;
        }
        Grid.SetColumn(buttons, 1);
        return new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 10, Children = { words, buttons } };
    }

    private Button Does(AppRow app, string action)
    {
        var button = new Button { Content = Words.T(action) };
        AutomationProperties.SetName(button, $"{Words.T(action)}: {app.Name}");
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            await _act(app, action);
            button.IsEnabled = true;
        };
        return button;
    }

    private static TextBlock Said(string text, FontWeight weight = FontWeight.Normal, double size = 14) =>
        new() { Text = text, FontWeight = weight, FontSize = size, TextWrapping = TextWrapping.Wrap };

    private static Button Named(string words)
    {
        var button = new Button { Content = words, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(button, words);
        return button;
    }
}
