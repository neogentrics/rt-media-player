using System.Collections.Specialized;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.App.ViewModels;

// What the playlist shows beyond file names: each file's own title, artist, album and length,
// read quietly in the background, and how many there are.
public partial class MainViewModel
{
    private readonly Queue<QueueItem> _unread = new();
    private bool _reading;
    private bool _closed;

    [ObservableProperty] private string _playlistSummary = "";

    private void WatchPlaylist() =>
        ((INotifyCollectionChanged)Queue.Items).CollectionChanged += (_, e) =>
        {
            if (e.Action is NotifyCollectionChangedAction.Add)
                foreach (QueueItem item in e.NewItems!) _unread.Enqueue(item);
            if (e.Action is NotifyCollectionChangedAction.Reset) _unread.Clear();
            Summarise();
            ReadNext();
        };

    /// <summary>The window has closed: read nothing more.</summary>
    public void Close()
    {
        _closed = true;
        StopMeasuring();
    }

    // One file at a time, away from the window's thread.
    private async void ReadNext()
    {
        if (_reading) return;
        _reading = true;
        // After whatever is adding to the list has finished.
        await Task.Yield();
        while (!_closed && _unread.TryDequeue(out var item))
        {
            if (!MayLookAt(item) || item.Details != TrackDetails.None) continue;
            var tags = await Task.Run(() => MediaTags.Read(item.Path));
            Note(item, tags);
        }
        _reading = false;
    }

    // Nothing on another computer is touched until the person plays it.
    private static bool MayLookAt(QueueItem item) =>
        item.Problem == QueueProblem.None && item.Computer is null && !WebAddress.Is(item.Path)
        && !item.Path.StartsWith(@"\\", StringComparison.Ordinal) && !item.Path.StartsWith("//", StringComparison.Ordinal);

    private void Note(QueueItem item, MediaTags tags)
    {
        var length = tags.Length > TimeSpan.Zero ? tags.Length : item.Details.Length;
        item.Details = new TrackDetails(tags.Title, tags.Artist, tags.Album, length) { Genre = tags.Genre };
        Summarise();
        // Whether a folder is a book can depend on what its files say.
        if (_shown is not null) RefreshBook();
    }

    // The player knows the length better than the tags do, and for files that have none.
    private void NoteLength(TimeSpan length)
    {
        if (_resume is not null || Queue.Current is not { } item || item != _shown) return;
        if (Math.Abs((item.Details.Length - length).TotalSeconds) < 1) return;
        item.Details = item.Details with { Length = length };
        Summarise();
    }

    private void Summarise()
    {
        var count = Queue.Items.Count;
        var total = TimeSpan.FromTicks(Queue.Items.Sum(i => i.Details.Length.Ticks));
        PlaylistSummary = count == 0 ? ""
            : (count == 1 ? Words.T("1 file") : Words.F("{0} files", count)) + (total > TimeSpan.Zero ? $" · {Clock(total)}" : "");
    }
}
