using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.Views;

// The disc page's buttons, and watching for a disc being put in.
public partial class MainWindow
{
    private readonly DispatcherTimer _discs = new() { Interval = TimeSpan.FromSeconds(3) };

    private void SetUpDiscs()
    {
        var discs = Model.Discs;
        var view = LibraryPages.FindControl<DiscView>("DiscPage")!;
        Button Named(string id) => view.FindControl<Button>(id)!;

        Named("PlayDiscButton").Click += (_, _) => Model.PlayDisc();
        Named("ShuffleDiscButton").Click += (_, _) => Model.PlayDisc(shuffle: true);
        Named("PlayDvdButton").Click += (_, _) => Model.PlayDvd();
        Named("PlayDvdFilmButton").Click += (_, _) => Model.PlayDvdFilm();
        OnChosen(view.FindControl<ListBox>("VideoList")!, row => Model.PlayDvd(((DvdRow)row).Number));
        Named("QueueDiscButton").Click += (_, _) => Model.QueueDisc();
        Named("EjectButton").Click += async (_, _) => await Model.EjectDisc();
        Named("BackToDiscButton").Click += (_, _) => discs.Look(null);
        Named("ForgetDiscsButton").Click += (_, _) => discs.ForgetSeen();

        var tracks = view.FindControl<ListBox>("TrackList")!;
        OnChosen(tracks, row =>
        {
            // Only the disc that is in can be played.
            if (discs.CanPlay) Model.PlayDisc(discs.Rows.ToList().IndexOf((DiscRow)row));
        });
        var files = view.FindControl<ListBox>("DiscFileList")!;
        OnChosen(files, row => Model.Open([((DiscFileRow)row).Path]));
        var seen = view.FindControl<ListBox>("SeenList")!;
        seen.SelectionChanged += (_, _) =>
        {
            if (seen.SelectedItem is SeenRow row) discs.Look(row.Disc);
        };

        discs.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(DiscViewModel.DriveEntries)) ListDriveButtons();
            if (e.PropertyName is nameof(DiscViewModel.Heading)) MarkDriveButtons();
            if (e.PropertyName == nameof(DiscViewModel.Looking) && discs.Looking is null) seen.SelectedItem = null;
        };
        ListDriveButtons();
        Model.Library.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LibraryViewModel.Plugged)) ListUsbButtons();
        };

        _discs.Tick += async (_, _) =>
        {
            await discs.Check();
            await Model.Library.CheckDrives();
        };
        Opened += async (_, _) =>
        {
            _discs.Start();
            await discs.Check();
            await Model.Library.CheckDrives();
        };
        Closed += (_, _) => _discs.Stop();
    }

    private void ListDriveButtons()
    {
        DriveButtons.Children.Clear();
        foreach (var entry in Model.Discs.DriveEntries)
        {
            var button = Entry(entry.Name, entry.Drive);
            button.Click += async (_, _) =>
            {
                ShowPage(LibraryPageKind.Discs);
                await Model.Discs.Choose(entry.Drive);
            };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 2 };
            var eject = EjectFor(entry);
            Grid.SetColumn(eject, 1);
            row.Children.Add(button);
            row.Children.Add(eject);
            DriveButtons.Children.Add(row);
        }
        DriveButtons.IsVisible = DriveButtons.Children.Count > 0;
        MarkDriveButtons();
    }

    // Beside each drive: opens it whatever disc is in.
    private Button EjectFor(DriveEntry entry)
    {
        var button = new Button
        {
            Theme = (ControlTheme)this.FindResource("Nav")!,
            Content = new PathIcon { Width = 13, Height = 13, Data = Geometry.Parse("M12,3 L22,15 L2,15 Z M2,18 L22,18 L22,21 L2,21 Z") },
            Padding = new Thickness(10, 0),
            Tag = entry.Drive
        };
        var name = Words.F("Eject {0}", entry.Name);
        AutomationProperties.SetName(button, name);
        ToolTip.SetTip(button, name);
        button.Click += async (_, _) => await Model.EjectDisc(entry.Drive);
        return button;
    }

    private void ListUsbButtons()
    {
        UsbButtons.Children.Clear();
        foreach (var drive in Model.Library.Plugged)
        {
            var button = Entry(drive.Name, drive);
            button.Click += async (_, _) =>
            {
                ShowPage(LibraryPageKind.Drive);
                await Model.Library.OpenDrive(drive);
                MarkDriveButtons();
            };
            UsbButtons.Children.Add(button);
        }
        UsbButtons.IsVisible = UsbButtons.Children.Count > 0;
        MarkDriveButtons();
    }

    private Button Entry(string name, object tag)
    {
        var button = new Button
        {
            Theme = (ControlTheme)this.FindResource("Nav")!,
            Content = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis },
            Tag = tag
        };
        AutomationProperties.SetName(button, name);
        ToolTip.SetTip(button, name);
        return button;
    }

    // The entry whose page is up is lit, as the other places in the sidebar are.
    private void MarkDriveButtons()
    {
        var up = LibraryPages.IsVisible && Model.Library.Page == LibraryPageKind.Discs;
        foreach (var button in DriveButtons.Children.OfType<Grid>().Select(g => (Button)g.Children[0]))
            button.Classes.Set("on", up && (string?)button.Tag == Model.Discs.Current);
        var usb = LibraryPages.IsVisible && Model.Library.Page == LibraryPageKind.Drive;
        foreach (var button in UsbButtons.Children.OfType<Button>())
            button.Classes.Set("on", usb && Equals(button.Tag, Model.Library.Drive));
    }

    /// <summary>Plays the disc that is in, or shows the page that says there is none.</summary>
    private void PlayDiscOrShow()
    {
        if (Model.Discs.Disc is not null) Model.PlayDisc();
        else if (Model.Discs.CanPlayDvd) Model.PlayDvd();
        else ShowPage(LibraryPageKind.Discs);
    }

    private async void EjectOrShow()
    {
        if (!Model.Discs.HasDrive) ShowPage(LibraryPageKind.Discs);
        else await Model.EjectDisc();
    }
}
