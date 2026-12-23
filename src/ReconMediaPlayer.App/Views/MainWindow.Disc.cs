using Avalonia.Controls;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;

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
            if (e.PropertyName == nameof(DiscViewModel.Available)) DiscsButton.IsVisible = discs.Available;
            if (e.PropertyName == nameof(DiscViewModel.Looking) && discs.Looking is null) seen.SelectedItem = null;
        };
        DiscsButton.IsVisible = discs.Available;

        _discs.Tick += async (_, _) => await discs.Check();
        Opened += async (_, _) =>
        {
            _discs.Start();
            await discs.Check();
        };
        Closed += (_, _) => _discs.Stop();
    }

    /// <summary>Plays the disc that is in, or shows the page that says there is none.</summary>
    private void PlayDiscOrShow()
    {
        if (Model.Discs.Disc is null) ShowPage(LibraryPageKind.Discs);
        else Model.PlayDisc();
    }

    private async void EjectOrShow()
    {
        if (Model.Discs.Disc is null) ShowPage(LibraryPageKind.Discs);
        else await Model.EjectDisc();
    }
}
