using Avalonia.Controls;
using Avalonia.Input;
using ReconMediaPlayer.App.ViewModels;

namespace ReconMediaPlayer.App.Views;

/// <summary>Chapters, bookmarks and the sleep timer: shown where the play queue is.</summary>
public partial class BookPanel : UserControl
{
    public BookPanel()
    {
        InitializeComponent();
        // A click or Enter goes there; only moving about the list doesn't.
        ChapterList.Tapped += (_, e) =>
        {
            if ((e.Source as Control)?.DataContext is ChapterRow row) Go(row);
        };
        ChapterList.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || ChapterList.SelectedItem is not ChapterRow row) return;
            Go(row);
            e.Handled = true;
        };
    }

    private void Go(ChapterRow row) => (DataContext as MainViewModel)?.GoToChapterCommand.Execute(row);
}
