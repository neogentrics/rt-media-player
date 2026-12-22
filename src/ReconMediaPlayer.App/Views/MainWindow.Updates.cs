using Avalonia.Threading;

namespace ReconMediaPlayer.App.Views;

public partial class MainWindow
{
    // Shortly after starting, then every six hours for a window left open (the same as RT Markdown Reader).
    private readonly DispatcherTimer _updates = new() { Interval = TimeSpan.FromSeconds(8) };

    private void SetUpUpdates()
    {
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

    public void RestartToUpdate()
    {
        // The restart doesn't close the window the usual way, so the place is noted here.
        if (_store is not null) Keep();
        Model.Updater?.RestartAndInstall();
    }

    // Not over a picture filling the screen: it waits until that is left.
    private void PlaceUpdateCard() => UpdateCard.IsVisible = Model.ShowUpdateCard && !IsFullScreen;
}
