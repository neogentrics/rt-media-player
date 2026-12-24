using Avalonia.Controls;

namespace ReconMediaPlayer.App.Views;

/// <summary>Files the system gives the app: at start, from a second copy, or a Mac's "Open with".</summary>
public partial class MainWindow
{
    // Choosing several files at once can start a copy for each, one after another.
    private static readonly TimeSpan Together = TimeSpan.FromSeconds(3);
    private DateTime _lastGiven = DateTime.MinValue;

    /// <summary>
    /// Opens them in place of the queue; ones that follow straight after are added to it. With
    /// none, the window only comes to the front.
    /// </summary>
    public void Given(IReadOnlyList<string> paths)
    {
        BringForward();
        if (paths.Count == 0) return;
        var follows = DateTime.UtcNow - _lastGiven < Together;
        _lastGiven = DateTime.UtcNow;
        if (follows) Model.Add(paths);
        else Model.Open(paths);
    }

    private void BringForward()
    {
        Window window = _skinWindow as Window ?? this;
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Show();
        window.Activate();
    }
}
