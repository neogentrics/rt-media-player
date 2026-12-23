using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Queue;

/// <param name="Style">Set when what was opened is one playlist and nothing else.</param>
/// <param name="Playlist">That playlist's file.</param>
/// <param name="Unreadable">Playlists that couldn't be read.</param>
/// <param name="OneList">What was opened is one playlist, of any kind, and nothing else.</param>
public sealed record QueueSource(
    List<QueueItem> Items, M3uStyle? Style, List<string> Unreadable, string? Playlist = null, bool OneList = false);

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
        var oneList = false;

        foreach (var path in all)
        {
            if (M3u.IsPlaylist(path) && File.Exists(path))
            {
                try
                {
                    var list = M3u.Read(path);
                    items.AddRange(list.Items);
                    // Only an M3U list is the queue's own file: saving must not rewrite another kind unasked.
                    oneList = all.Count == 1;
                    if (oneList && M3u.IsM3u(path)) (style, playlist) = (list.Style, path);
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

        return new QueueSource(items, style, unreadable, playlist, oneList);
    }
}
