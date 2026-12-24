using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Library;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.App.ViewModels;

/// <summary>One line of the chapter list: a place in the file, or one file of a folder's book.</summary>
public sealed partial class ChapterRow(int number, string title, TimeSpan start, QueueItem? part) : ObservableObject
{
    public int Number { get; } = number;
    public string Title { get; } = title;
    public TimeSpan Start { get; } = start;
    public QueueItem? Part { get; } = part;
    public string Time => Part is null ? MainViewModel.Clock(Start) : Part.Details.Time;
    public string Says => $"{Number}. {Title}";

    [ObservableProperty] private bool _isCurrent;
}

/// <summary>A bookmark on screen. Its name is a note the person can type into.</summary>
public sealed partial class BookmarkRow(Bookmark mark, Books books) : ObservableObject
{
    public Bookmark Mark { get; } = mark;
    public string Time => MainViewModel.Clock(TimeSpan.FromSeconds(Mark.Seconds));

    public string Name
    {
        get => Mark.Name;
        set
        {
            books.Rename(Mark, value ?? "");
            books.Save();
        }
    }
}

// Books and other long listening: chapters, the place in each file, bookmarks and the sleep timer.
public partial class MainViewModel
{
    private readonly SleepTimer _sleep = new();
    private DispatcherTimer? _sleepTick;
    private TimeSpan? _sleepAt; // the end of chapter being waited for
    private bool _sleptNow;     // the timer is switching itself off
    private IReadOnlyList<Chapter> _sheetChapters = [];
    private IReadOnlyList<Chapter>? _engineChapters; // null while the engine hasn't been asked
    private string? _tabChosenFor;

    public Books Books { get; private set; } = null!;

    /// <summary>The chapters inside the file that is on screen.</summary>
    public IReadOnlyList<Chapter> FileChapters => _sheetChapters.Count > 1 ? _sheetChapters : _engineChapters ?? [];

    public ObservableCollection<ChapterRow> ChapterRows { get; } = [];
    public ObservableCollection<BookmarkRow> BookmarkRows { get; } = [];

    /// <summary>There is something to show beside the play queue.</summary>
    [ObservableProperty] private bool _hasBook;

    /// <summary>The chapters are shown in place of the play queue.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PanelTab))]
    private bool _showChapters;

    /// <summary>The same, for the two tabs: 0 the queue, 1 the chapters.</summary>
    public int PanelTab
    {
        get => ShowChapters ? 1 : 0;
        set
        {
            if (value >= 0) ShowChapters = value == 1;
        }
    }

    public bool AddBookmarkPossible => NotedPath is not null;

    [ObservableProperty] private bool _hasChapterRows;
    [ObservableProperty] private bool _hasBookmarks;
    [ObservableProperty] private string _bookNote = "";

    [ObservableProperty] private IReadOnlyList<string> _sleepChoices = Said("No timer", "15 minutes", "30 minutes", "60 minutes", "End of chapter");
    [ObservableProperty] private int _sleepIndex;
    [ObservableProperty] private string _sleepText = "";

    /// <summary>The numbered files of the shown file's folder, when there are several.</summary>
    private IReadOnlyList<QueueItem> Parts => _shown is { } item ? Books.Parts(Queue.Items, item) : [];

    public bool CanBeBook => Parts.Count > 0;

    public bool IsFolderBook
    {
        get
        {
            var parts = Parts;
            if (parts.Count == 0) return false;
            return Books.Folder(Path.GetDirectoryName(parts[0].Path)!)?.IsBook ?? Books.LooksLikeBook(parts);
        }
        set
        {
            if (Parts is not { Count: > 0 } parts) return;
            Books.SayBook(Path.GetDirectoryName(parts[0].Path)!, value);
            RefreshBook();
            ShowChapters = value && HasBook;
        }
    }

    // A file whose places and bookmarks may be kept.
    private string? NotedPath => _shown is { Problem: QueueProblem.None } item
        && item.Path != PracticePath && !WebAddress.Is(item.Path) && !IsDiscTrack(item.Path) ? item.Path : null;

    private bool Active => Engine.State is PlayerState.Playing or PlayerState.Paused;

    private TimeSpan Now => Active ? Engine.Position : TimeSpan.FromSeconds(PositionSeconds);

    // Something else is on screen.
    private void LeaveBook()
    {
        _sheetChapters = [];
        _engineChapters = null;
        _sleepAt = null;
        BookNote = "";
    }

    // Away from the window's thread: the chapters a cue sheet gives this file.
    private static IReadOnlyList<Chapter> SheetChapters(QueueItem item)
    {
        try
        {
            var sheet = item.Cue ?? CueSheet.Beside(item.Path);
            if (sheet is null || !File.Exists(sheet)) return [];
            return CueSheet.Read(sheet)?.TracksOf(item.Path)
                .Select((t, i) => new Chapter(t.Title ?? Words.F("Track {0}", i + 1), t.Start))
                .ToList() ?? [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return [];
        }
    }

    /// <summary>Brings the chapter list, the bookmarks and the tab up to date.</summary>
    public void RefreshBook()
    {
        var inside = FileChapters;
        var book = inside.Count == 0 && IsFolderBook;
        var rows = inside.Count > 1
            ? inside.Select((c, i) => (Title: c.Title.Length > 0 ? c.Title : Words.F("Chapter {0}", i + 1), c.Start, Part: (QueueItem?)null)).ToList()
            : book ? Parts.Select(p => (Title: p.ShownTitle, Start: TimeSpan.Zero, Part: (QueueItem?)p)).ToList()
            : [];
        if (!rows.SequenceEqual(ChapterRows.Select(r => (r.Title, r.Start, r.Part))))
        {
            ChapterRows.Clear();
            foreach (var row in rows) ChapterRows.Add(new ChapterRow(ChapterRows.Count + 1, row.Title, row.Start, row.Part));
        }
        HasChapterRows = ChapterRows.Count > 0;
        MarkCurrentChapter(Now);

        var marks = NotedPath is { } path ? Books.Bookmarks(path) : [];
        if (!marks.SequenceEqual(BookmarkRows.Select(r => r.Mark)))
        {
            BookmarkRows.Clear();
            foreach (var mark in marks) BookmarkRows.Add(new BookmarkRow(mark, Books));
        }
        HasBookmarks = BookmarkRows.Count > 0;

        var long_ = NotedPath is { } noted && Books.IsLong(noted, TimeSpan.FromSeconds(DurationSeconds));
        HasBook = NotedPath is not null && (HasChapterRows || HasBookmarks || long_);
        OnPropertyChanged(nameof(CanBeBook));
        OnPropertyChanged(nameof(IsFolderBook));

        // A book opens on its chapters, once: after that the tab is the person's choice.
        if (!HasBook) ShowChapters = false;
        else if (HasChapterRows && !HasPicture && NotedPath is { } shown)
        {
            var key = book ? Path.GetDirectoryName(shown)! : shown;
            if (key == _tabChosenFor) return;
            _tabChosenFor = key;
            ShowChapters = true;
        }
    }

    private void MarkCurrentChapter(TimeSpan position)
    {
        var current = FileChapters.Count > 1 ? Chapters.At(FileChapters, position) : -1;
        for (var i = 0; i < ChapterRows.Count; i++)
        {
            var row = ChapterRows[i];
            row.IsCurrent = row.Part is null ? i == current : row.Part == _shown;
        }
    }

    /// <summary>Called as the time moves: finds the file's own chapters and keeps the place.</summary>
    private void FollowBook()
    {
        var position = Engine.Position;
        if (_engineChapters is null && position > TimeSpan.Zero)
        {
            var found = Engine.FileChapters;
            // They can take a moment to appear; after a few seconds there are none.
            if (found.Count > 0 || position > TimeSpan.FromSeconds(3))
            {
                _engineChapters = found;
                RefreshBook();
            }
        }
        if (!HasBook && NotedPath is { } path && Books.IsLong(path, Engine.Duration)) RefreshBook();
        MarkCurrentChapter(position);
        KeepPlace(position);
    }

    private void KeepPlace(TimeSpan position)
    {
        if (!RememberRecent || NotedPath is not { } path || _shown!.Computer is not null) return;
        var book = IsFolderBook;
        if (!book && !Books.IsLong(path, Engine.Duration)) return;
        Books.Leave(path, position, Engine.Duration);
        if (book && position >= TimeSpan.FromSeconds(2)) Books.LeaveFolder(Path.GetDirectoryName(path)!, path);
    }

    // Where a file the person chose carries on from.
    private TimeSpan PlaceFor(QueueItem item)
    {
        if (!RememberRecent || item.Computer is not null || WebAddress.Is(item.Path) || IsDiscTrack(item.Path))
            return TimeSpan.Zero;
        return Books.Place(item.Path);
    }

    /// <summary>
    /// When what was opened is a book in a folder, the file it was left in; otherwise null.
    /// </summary>
    private QueueItem? BookLeftAt()
    {
        if (!RememberRecent || Shuffle || Queue.Items.Count < 2) return null;
        var parts = Books.Parts(Queue.Items, Queue.Items[0]);
        if (parts.Count != Queue.Items.Count) return null;
        var file = Books.Folder(Path.GetDirectoryName(parts[0].Path)!)?.File;
        return file is null ? null : parts.FirstOrDefault(p => MediaLibrary.PathComparer.Equals(p.Path, file));
    }

    private void JumpTo(TimeSpan position)
    {
        if (_shown is not { } item) return;
        _sleepAt = null;
        BookNote = "";
        if (Active) PositionSeconds = position.TotalSeconds;
        else PlayItem(Queue.Current == item ? item : Queue.Current, from: position);
        MarkCurrentChapter(position);
    }

    [RelayCommand]
    private void GoToChapter(ChapterRow? row)
    {
        if (row is null) return;
        if (row.Part is { } part) PlayChosen(part);
        else JumpTo(row.Start);
    }

    [RelayCommand]
    private void GoToBookmark(BookmarkRow? row)
    {
        if (row is not null) JumpTo(TimeSpan.FromSeconds(row.Mark.Seconds));
    }

    [RelayCommand]
    private void DeleteBookmark(BookmarkRow? row)
    {
        if (row is null || NotedPath is not { } path) return;
        Books.Unmark(path, row.Mark);
        RefreshBook();
    }

    /// <summary>Marks where the file is now. False when there is nothing to mark.</summary>
    public bool AddBookmark()
    {
        if (NotedPath is not { } path) return false;
        var position = Now;
        var chapter = FileChapters.Count > 1 ? Chapters.At(FileChapters, position) : -1;
        var name = chapter >= 0 ? FileChapters[chapter].Title : _shown!.ShownTitle;
        Books.Mark(path, position, name);
        RefreshBook();
        ShowChapters = HasBook;
        return true;
    }

    [RelayCommand]
    private void Mark() => AddBookmark();

    [RelayCommand]
    private void SkipBack() => SkipBy(-15);

    [RelayCommand]
    private void SkipAhead() => SkipBy(30);

    public void SkipBy(int seconds)
    {
        if (DurationSeconds <= 0) return;
        PositionSeconds = Math.Clamp(PositionSeconds + seconds, 0, DurationSeconds);
    }

    [RelayCommand]
    private void StartOver()
    {
        BookNote = "";
        JumpTo(TimeSpan.Zero);
    }

    // Next and Previous go by chapter inside a file that has them.
    private bool NextChapter()
    {
        if (!Active || FileChapters.Count < 2) return false;
        var next = Chapters.At(FileChapters, Engine.Position) + 1;
        if (next >= FileChapters.Count) return false;
        JumpTo(FileChapters[next].Start);
        return true;
    }

    private bool PreviousChapter()
    {
        if (!Active || FileChapters.Count < 2) return false;
        var position = Engine.Position;
        var current = Chapters.At(FileChapters, position);
        if (current < 0) return false;
        if (position - FileChapters[current].Start > TimeSpan.FromSeconds(3)) JumpTo(FileChapters[current].Start);
        else if (current > 0) JumpTo(FileChapters[current - 1].Start);
        else return false;
        return true;
    }

    partial void OnSleepIndexChanged(int value)
    {
        // A picker whose list is swapped says nothing is chosen for a moment.
        if (value < 0 || (SleepChoice)value == _sleep.Choice) return;
        _sleep.Set((SleepChoice)Math.Max(0, value), DateTime.UtcNow);
        _sleepAt = null;
        // Going off by itself leaves the sound down until it has paused.
        if (!_sleptNow) Engine.Fade = 1;
        if (_sleep.Choice == SleepChoice.Off)
        {
            _sleepTick?.Stop();
            SleepText = "";
            return;
        }
        if (_sleepTick is null)
        {
            _sleepTick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            _sleepTick.Tick += (_, _) => SleepStep(DateTime.UtcNow);
        }
        _sleepTick.Start();
        SleepStep(DateTime.UtcNow);
    }

    // How long the chapter being listened to still runs, at the speed it is played.
    private TimeSpan? ChapterLeft()
    {
        if (_sleep.Choice != SleepChoice.EndOfChapter || Engine.State != PlayerState.Playing) return null;
        var position = Engine.Position;
        if (_sleepAt is null)
        {
            var next = FileChapters.FirstOrDefault(c => c.Start > position + TimeSpan.FromMilliseconds(500));
            _sleepAt = next?.Start ?? (Engine.Duration > TimeSpan.Zero ? Engine.Duration : null);
        }
        return _sleepAt is { } end ? TimeSpan.FromTicks((long)((end - position).Ticks / Math.Max(0.1, Speed))) : null;
    }

    /// <summary>One step of the sleep timer: fades, and pauses when the time is up.</summary>
    public void SleepStep(DateTime now)
    {
        if (_sleep.Choice == SleepChoice.Off) return;
        var chapterLeft = ChapterLeft();
        var (level, stop) = _sleep.Tick(now, chapterLeft);
        var left = _sleep.Left(now, chapterLeft);
        SleepText = _sleep.Choice == SleepChoice.EndOfChapter ? Words.T("Stops at the end of the chapter")
            : Words.F("Stops in {0}", Clock(left > TimeSpan.Zero ? left.Value : TimeSpan.Zero));
        Engine.Fade = level;
        if (!stop) return;
        var playing = Engine.State == PlayerState.Playing;
        _sleptNow = playing;
        if (playing) Engine.Pause();
        SleepIndex = 0;
        _sleptNow = false;
    }

    // At the end of a file while waiting for the chapter's end: the next one waits for Play.
    private bool SleepsAtEnd()
    {
        if (_sleep.Choice != SleepChoice.EndOfChapter) return false;
        SleepIndex = 0;
        if (Queue.Next(finished: true) is not { } next) return true;
        Show(next);
        SetTime(TimeSpan.Zero, TimeSpan.Zero);
        _resume = next;
        ReadTags(next);
        return true;
    }
}
