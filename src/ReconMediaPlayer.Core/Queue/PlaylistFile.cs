using System.Security.Cryptography;

namespace ReconMediaPlayer.Core.Queue;

/// <summary>
/// Which playlist file the queue belongs to, and whether the queue holds anything that would be
/// lost by closing. A queue that was only opened to be played, or was just saved, holds nothing
/// of the person's own; one they added to, took from or reordered does.
/// </summary>
public sealed class PlaylistFile
{
    private List<string> _held = [];

    /// <summary>The playlist file, or null when the queue has never been one.</summary>
    public string? Path { get; private set; }

    /// <summary>A fingerprint of the file as last read or written, to notice a change from outside.</summary>
    public string? Stamp { get; private set; }

    /// <summary>The entries that need no saving.</summary>
    public IReadOnlyList<string> Held => _held;

    /// <summary>The queue as it stands needs no saving: it was just opened, or just written.</summary>
    public void Hold(IEnumerable<QueueItem> items, string? path = null)
    {
        _held = items.Select(i => i.Path).ToList();
        Path = path is null ? null : System.IO.Path.GetFullPath(path);
        Stamp = Path is null ? null : StampOf(Path);
    }

    /// <summary>Brings back what <see cref="Path"/>, <see cref="Stamp"/> and <see cref="Held"/> said last time.</summary>
    public void Restore(string? path, string? stamp, IEnumerable<string> held)
    {
        _held = held.ToList();
        Path = path;
        Stamp = stamp;
    }

    /// <summary>The same file under a new name.</summary>
    public void Moved(string path) => Path = System.IO.Path.GetFullPath(path);

    public bool IsUnsaved(IEnumerable<QueueItem> items)
    {
        var now = items.Select(i => i.Path).ToList();
        // An empty queue is a new one: there is nothing to keep.
        return now.Count > 0 && !now.SequenceEqual(_held);
    }

    /// <summary>The file is gone, or isn't what this app last saw: writing over it could lose something.</summary>
    public bool ChangedOutside => Path is not null && (Stamp is null || StampOf(Path) != Stamp);

    private static string? StampOf(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(file));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
