using Avalonia.Controls;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.Views;

// Chapters and bookmarks: the second tab beside the play queue, and their part of the menus.
public partial class MainWindow
{
    private void ShowBook()
    {
        if (!Model.AddBookmarkPossible && !Model.HasBook)
        {
            Flash(Words.T("Play something first."));
            return;
        }
        LeavePage();
        Model.ShowQueue = true;
        Model.HasBook = true;
        Model.ShowChapters = true;
    }

    private void ToggleBook()
    {
        if (Model.CanBeBook) Model.IsFolderBook = !Model.IsFolderBook;
        else Flash(Words.T("Play something first."));
    }

    private void AddBookmark()
    {
        if (!Model.AddBookmark()) Flash(Words.T("Play something first."));
        else Flash(Words.T("Bookmark added"));
    }

    private IEnumerable<Control> BookItems()
    {
        yield return new Separator();
        yield return Run("Back 15 seconds", "Back 15 seconds");
        yield return Run("Skip ahead 30 seconds", "Skip ahead 30 seconds");
        yield return Run("Add _bookmark", "Add bookmark");
        yield return Run("Chapters and bookmarks", "Chapters and bookmarks");
        if (Model.ChapterRows.Count > 0)
            yield return Choices("_Chapters", Model.ChapterRows.Select(r => r.Says),
                Model.ChapterRows.ToList().FindIndex(r => r.IsCurrent), i => Model.GoToChapterCommand.Execute(Model.ChapterRows[i]));
        yield return Choices("Sleep ti_mer", Model.SleepChoices, Model.SleepIndex, i => Model.SleepIndex = i);
        if (Model.CanBeBook)
            yield return Tick("Treat this folder as a book", Model.IsFolderBook, () => Model.IsFolderBook = !Model.IsFolderBook);
    }
}
