using Avalonia.Threading;

namespace ReconMediaPlayer.App.Views;

public partial class MainWindow
{
    // Shortly after starting, then every six hours for a window left open (the same as RT Markdown Reader).
    private readonly DispatcherTimer _updates = new() { Interval = TimeSpan.FromSeconds(8) };

    /// <summary>How long a note stays on the screen.</summary>
    public TimeSpan NoteStays { get => _noteTimer.Interval; set => _noteTimer.Interval = value; }

    private readonly DispatcherTimer _noteTimer = new() { Interval = TimeSpan.FromSeconds(8) };

    private void SetUpNotes()
    {
        NoteCloseButton.Click += (_, _) => Model.Message = "";
        _noteTimer.Tick += (_, _) =>
        {
            _noteTimer.Stop();
            // A count that is still going up stays until it is done.
            if (!Model.IsMeasuring) Model.Message = "";
        };
        Model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(ViewModels.MainViewModel.Message)) return;
            _noteTimer.Stop();
            if (Model.Message.Length > 0) _noteTimer.Start();
        };
        Closed += (_, _) => _noteTimer.Stop();
    }

    private void SetUpUpdates()
    {
        SetUpNotes();
        RestartButton.Click += (_, _) => RestartToUpdate();
        _updates.Tick += async (_, _) =>
        {
            _updates.Interval = TimeSpan.FromHours(6);
            if (Model.CheckUpdates) await Model.LookForUpdate(asked: false);
        };
        Opened += (_, _) =>
        {
            if (Model.Updater?.Version is not null) _updates.Start();
        };
        Closed += (_, _) =>
        {
            _updates.Stop();
            if (Model.ReadyVersion is not null) Model.Updater?.InstallAfterExit();
        };
    }

    public async void RestartToUpdate()
    {
        // Restarting closes the app, so it waits for the playlist like closing does.
        if (Model.Updater?.ClosesApp == true && !await SavePlaylist()) return;
        // The restart doesn't close the window the usual way, so the place is noted here.
        if (_store is not null) Keep();
        Model.Updater?.RestartAndInstall();
    }

    // Not over a picture filling the screen: it waits until that is left.
    private void PlaceUpdateCard() => UpdateCard.IsVisible = Model.ShowUpdateCard && !IsFullScreen;
}
