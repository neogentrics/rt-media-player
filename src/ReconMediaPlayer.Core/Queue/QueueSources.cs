using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Queue;

/// <param name="Style">Set when what was opened is one playlist and nothing else.</param>
/// <param name="Playlist">That playlist's file.</param>
/// <param name="Unreadable">Playlists that couldn't be read.</param>
public sealed record QueueSource(List<QueueItem> Items, M3uStyle? Style, List<string> Unreadable, string? Playlist = null);

/// <summary>Turns files, folders and playlists the person opened into queue entries.</summary>
public static class QueueSources
{
    public static QueueSource Load(IEnumerable<string> paths)
    {
        var all = paths.ToList();
        var items = new List<QueueItem>();
        var unreadable = new List<string>();
        M3uStyle? style = null;
        string? playlist = null;

        foreach (var path in all)
        {
            if (M3u.IsPlaylist(path) && File.Exists(path))
            {
                try
                {
                    var list = M3u.Read(path);
                    items.AddRange(list.Items);
                    if (all.Count == 1) (style, playlist) = (list.Style, path);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    unreadable.Add(path);
                }
            }
            else
            {
                items.AddRange(MediaFiles.Expand([path]).Select(f => new QueueItem(Path.GetFullPath(f))));
            }
        }

        return new QueueSource(items, style, unreadable, playlist);
    }
}
