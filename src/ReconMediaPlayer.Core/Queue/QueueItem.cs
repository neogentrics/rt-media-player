using System.ComponentModel;

namespace ReconMediaPlayer.Core.Queue;

public enum QueueProblem
{
    None,
    WebAddress,
    OtherComputer,
    ListInsideList
}

/// <summary>One entry of the queue. The same file can be in the queue twice.</summary>
public sealed class QueueItem : INotifyPropertyChanged
{
    private bool _isCurrent;
    private int _number;
    private TrackDetails _details = TrackDetails.None;

    public QueueItem(string path, string? title = null)
    {
        Path = path;
        Title = string.IsNullOrWhiteSpace(title) ? System.IO.Path.GetFileNameWithoutExtension(path) : title;
    }

    /// <summary>The full path of the file, or the address as written if it can't be played.</summary>
    public string Path { get; }

    public string Title { get; }

    /// <summary>The cue sheet that names this file's tracks, when it was opened through one.</summary>
    public string? Cue { get; init; }

    public QueueProblem Problem { get; internal set; }

    /// <summary>The computer to ask about before this entry may be opened, if there is one.</summary>
    public string? Computer { get; internal init; }

    /// <summary>The person said yes to opening files on that computer.</summary>
    public void Allow()
    {
        if (Computer is not null) Problem = QueueProblem.None;
    }

    // What a loaded playlist said, so that saving it again changes nothing.
    internal IReadOnlyList<string>? Lines { get; init; }
    internal string? Written { get; init; }
    internal string? WrittenFrom { get; init; }

    public bool IsCurrent
    {
        get => _isCurrent;
        internal set
        {
            if (_isCurrent == value) return;
            _isCurrent = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsCurrent)));
        }
    }

    /// <summary>Its place in the list, counted from 1.</summary>
    public int Number
    {
        get => _number;
        internal set
        {
            if (_number == value) return;
            _number = value;
            Changed(nameof(Number));
        }
    }

    /// <summary>
    /// What the file says about itself, once read. Only for showing: saving a playlist uses
    /// what the playlist said.
    /// </summary>
    public TrackDetails Details
    {
        get => _details;
        set
        {
            if (_details == value) return;
            _details = value;
            Changed(nameof(Details));
            Changed(nameof(ShownTitle));
        }
    }

    public string ShownTitle => Details.Title ?? Title;

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>A file's own title, artist, album and length. Any part may be missing.</summary>
public sealed record TrackDetails(string? Title, string? Artist, string? Album, TimeSpan Length)
{
    public string? Genre { get; init; }

    public static TrackDetails None { get; } = new(null, null, null, TimeSpan.Zero);

    /// <summary>"3:32", or nothing while the length isn't known.</summary>
    public string Time => Length <= TimeSpan.Zero ? ""
        : Length.TotalHours >= 1 ? Length.ToString(@"h\:mm\:ss") : Length.ToString(@"m\:ss");
}
