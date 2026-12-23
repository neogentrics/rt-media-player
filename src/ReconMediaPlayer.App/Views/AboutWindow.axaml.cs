using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace ReconMediaPlayer.App.Views;

/// <summary>
/// The icon, the name and the version (marked portable if it is); four links with a line of
/// explanation each; the versions and system for a bug report, with a button to copy them; and
/// the licence and the open-source notices. A link is opened only when it is pressed.
/// </summary>
public partial class AboutWindow : Window
{
    public AboutWindow() => InitializeComponent();

    public AboutWindow(string version, bool portable, string? engineVersion, Action whatsNew) : this()
    {
        Localizer.Follow(this);
        VersionText.Text = (version.Length == 0 ? Words.T("A build from the source") : Words.F("Version {0}", version)) + (portable ? Words.T(", portable copy") : "");
        var details = AppInfo.Details(version, portable, engineVersion);
        DetailsText.Text = details;
        Footer.Text = Words.F("© {0} Recon Towers. All rights reserved.", DateTime.Now.Year);

        Link("Website", "The app's page on recontowers.com.", AppInfo.Website);
        Link("What's new in this version", "The release notes.", whatsNew);
        Link("Report a problem or suggest a feature", "Opens the issue forms on GitHub.", AppInfo.Issues);
        Link("Source code", "The project on GitHub.", AppInfo.Repository);

        LicenceButton.Click += (_, _) => Open(AppInfo.LicenceFile(version, "LICENSE"));
        NoticesButton.Click += (_, _) => Open(AppInfo.LicenceFile(version, "THIRD_PARTY_NOTICES.md"));
        CopyButton.Click += async (_, _) =>
        {
            if (Clipboard is { } clipboard) await clipboard.SetTextAsync(details);
        };
        CloseButton.Click += (_, _) => Close();
    }

    public IReadOnlyList<string> LinkNames => Links.Children.OfType<StackPanel>()
        .Select(p => AutomationProperties.GetName(p.Children.OfType<Button>().Single()) ?? "").ToList();

    private void Link(string name, string explanation, string address) => Link(name, explanation, () => Open(address));

    private void Link(string name, string explanation, Action press)
    {
        name = Words.T(name);
        explanation = Words.T(explanation);
        var button = new Button { Content = name, MinWidth = 250, HorizontalContentAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => press();
        Links.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children = { button, new TextBlock { Text = explanation, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Opacity = 0.85 } }
        });
    }

    private async void Open(string address)
    {
        if (Launcher is { } launcher) await launcher.LaunchUriAsync(new Uri(address));
    }
}
