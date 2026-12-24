using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;

namespace ReconMediaPlayer.App.Views;

// Closing never loses work: a changed playlist is saved where it came from, one that was never
// a file is asked a name, and nothing closes until it is saved or the person cancels.
public partial class MainWindow
{
    private bool _asking;

    /// <summary>Where to save the playlist, or null when the person cancels. The tests answer in its place.</summary>
    public Func<Task<string?>> PickPlaylistPath { get; set; } = null!;

    /// <summary>Says why saving failed. True to choose another file. The tests answer in its place.</summary>
    public Func<string, Task<bool>> OfferSaveAs { get; set; } = null!;

    private void SetUpSaving()
    {
        PickPlaylistPath = ShowSavePicker;
        OfferSaveAs = ShowSaveProblem;
        Model.SavePlaylistFirst = SavePlaylist;
        Closing += (_, e) =>
        {
            // Every way of closing comes through here: the close button, Exit, the keys, and the
            // system shutting down.
            if (Model.SaveByItself() == SaveResult.Saved) return;
            e.Cancel = true;
            Dispatcher.UIThread.Post(async () =>
            {
                if (await SavePlaylist()) Close();
            });
        };
    }

    /// <summary>True when nothing would be lost by closing or replacing the playlist.</summary>
    public async Task<bool> SavePlaylist()
    {
        if (_asking) return false; // a question about it is already up
        var result = Model.SaveByItself();
        if (result == SaveResult.Saved) return true;
        _asking = true;
        try
        {
            // The question needs the plain window to sit on.
            ShowPlain();
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            while (true)
            {
                if (result == SaveResult.Failed && !await OfferSaveAs(Model.Message)) return false;
                if (await PickPlaylistPath() is not { } path)
                {
                    Model.Message = Words.T("The playlist isn't saved yet. Save it, or clear it first.");
                    return false;
                }
                if (Model.Save(path)) return true;
                result = SaveResult.Failed;
            }
        }
        finally
        {
            _asking = false;
        }
    }

    private async Task<string?> ShowSavePicker()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Words.T("Save the playlist"),
            SuggestedFileName = "playlist",
            DefaultExtension = "m3u8",
            FileTypeChoices =
            [
                new FilePickerFileType(Words.T("M3U8 playlist")) { Patterns = ["*.m3u8"] },
                new FilePickerFileType(Words.T("M3U playlist")) { Patterns = ["*.m3u"] },
                new FilePickerFileType(Words.T("PLS playlist")) { Patterns = ["*.pls"] },
                new FilePickerFileType(Words.T("XSPF playlist")) { Patterns = ["*.xspf"] },
                new FilePickerFileType(Words.T("WPL playlist")) { Patterns = ["*.wpl"] }
            ]
        });
        return file?.TryGetLocalPath();
    }

    private Task<bool> ShowSaveProblem(string why)
    {
        var saveAs = new Button { Content = Words.T("Save as…"), IsDefault = true };
        var keep = new Button { Content = Words.T("Keep it open"), IsCancel = true };
        var window = new Window
        {
            Title = Words.T("The playlist was not saved"),
            Icon = Icon,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(20),
                Spacing = 14,
                Children =
                {
                    new TextBlock { Text = why, TextWrapping = TextWrapping.Wrap },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Children = { saveAs, keep }
                    }
                }
            }
        };
        saveAs.Click += (_, _) => window.Close(true);
        keep.Click += (_, _) => window.Close(false);
        DressWindow(window, Skin);
        return window.ShowDialog<bool>(this);
    }
}
