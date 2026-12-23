using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Library;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.App.ViewModels;

// What the library asks of the player, and what the player tells the library.
public partial class MainViewModel
{
    public LibraryViewModel Library { get; }

    /// <summary>Whether what was played is listed and counted. Turning it off forgets both.</summary>
    [ObservableProperty] private bool _rememberRecent = true;

    partial void OnRememberRecentChanged(bool value)
    {
        Discs.Remember = value;
        if (value) return;
        Library.Recent = [];
        Library.ForgetPlays();
        Books.ForgetPlaces();
        Discs.ForgetSeen();
    }

    // A file on another computer isn't listed: choosing it from Home would reach out to that computer.
    private void Remember(QueueItem item, MediaTags tags)
    {
        if (!RememberRecent || item.Path == PracticePath || item.Computer is not null || WebAddress.Is(item.Path) || IsDiscTrack(item.Path)
            || item.Path.StartsWith(@"\\", StringComparison.Ordinal) || item.Path.StartsWith("//", StringComparison.Ordinal)) return;
        Library.Recent = Recent.With(Library.Recent, new RecentEntry(item.Path, tags.Title ?? item.Title, tags.Artist));
    }

    /// <summary>
    /// Plays entries from the library in place of the queue: from <paramref name="start"/>, or
    /// shuffled from anywhere.
    /// </summary>
    public void PlayEntries(IReadOnlyList<QueueItem> items, int start = 0, bool shuffle = false)
    {
        if (items.Count == 0) return;
        Replacing(() =>
        {
            Queue.Replace(items, null);
            Playlist.Hold(items); // it is all still in the library: nothing to save
            _failures = 0;
            _droppedSubtitles = [];
            _asking.Clear();
            Ask([]);
            if (shuffle)
            {
                Shuffle = true;
                Queue.Select(items[Random.Shared.Next(items.Count)]);
            }
            else Queue.Select(items[Math.Clamp(start, 0, items.Count - 1)]);
            PlayItem(Queue.Current, resume: !shuffle);
        });
    }

    /// <summary>Puts library entries at the end of the queue. An empty queue starts playing.</summary>
    public void QueueEntries(IReadOnlyList<QueueItem> items)
    {
        if (items.Count == 0) return;
        var empty = Queue.Items.Count == 0;
        Queue.Add(items);
        if (empty) PlayItem(Queue.Next());
    }

    /// <summary>
    /// Adds to one of the person's playlists. When the queue is that playlist, it goes into the
    /// queue too, so saving the queue later doesn't undo it.
    /// </summary>
    public bool AddToPlaylist(SavedPlaylist list, IReadOnlyList<QueueItem> items)
    {
        if (items.Count == 0) return false;
        if (Playlist.Path is { } open && MediaLibrary.PathComparer.Equals(open, list.Path) && !HasUnsavedPlaylist)
        {
            QueueEntries(items);
            return Save(open);
        }
        return Library.Change(() => Library.Shelf.Add(list, items));
    }

    /// <summary>Renames a playlist, and the queue follows it when it came from there.</summary>
    public bool RenamePlaylist(SavedPlaylist list, string name) => Library.Change(() =>
    {
        var renamed = Library.Shelf.Rename(list, name);
        if (Playlist.Path is { } open && MediaLibrary.PathComparer.Equals(open, list.Path)) Playlist.Moved(renamed.Path);
    });

    public bool DeletePlaylist(SavedPlaylist list) => Library.Change(() =>
    {
        Library.Shelf.Delete(list);
        // The queue stays as it is, and belongs to no file now.
        if (Playlist.Path is { } open && MediaLibrary.PathComparer.Equals(open, list.Path)) Playlist.Hold(Queue.Items);
    });

    /// <summary>Where the sound goes; empty for the computer's own choice.</summary>
    [ObservableProperty] private string _outputDevice = "";

    partial void OnOutputDeviceChanged(string value) => Engine.OutputDevice = value;

    /// <summary>For the picker in Settings: the computer's own choice first, then what the engine finds.</summary>
    public IReadOnlyList<(string Id, string Name)> OutputChoices()
    {
        List<(string Id, string Name)> found = [("", Words.T("The computer's own choice")), .. Engine.OutputDevices()];
        // A device that is unplugged just now stays chosen and listed, so it is used again when it is back.
        if (found.All(d => d.Id != OutputDevice)) found.Add((OutputDevice, Words.T("A device that isn't connected")));
        return found.DistinctBy(d => d.Id).ToList();
    }
}
