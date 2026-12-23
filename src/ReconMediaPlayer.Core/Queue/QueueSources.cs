using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Discs;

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
    private static QueueItem? CdaTrack(string path)
    {
        if (!OperatingSystem.IsWindows() || !path.EndsWith(".cda", StringComparison.OrdinalIgnoreCase)) return null;
        var name = System.IO.Path.GetFileNameWithoutExtension(path);
        var root = System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(path));
        if (root is not { Length: 3 } || !int.TryParse(name.AsSpan(name.TrimEnd("0123456789".ToCharArray()).Length), out var number))
            return null;
        var address = AudioCd.Address(root[..2], number);
        return AudioCd.Is(address) ? new QueueItem(address, name) : null;
    }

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
            // Windows shows a disc's tracks as tiny .cda files, which stand for the tracks.
            if (CdaTrack(path) is { } track) items.Add(track);
            else if (CueSheet.IsCue(path) && File.Exists(path))
            {
                try
                {
                    var album = CueSheet.Read(path);
                    if (album is null) unreadable.Add(path);
                    else items.AddRange(Entries(album, Path.GetFullPath(path)));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    unreadable.Add(path);
                }
            }
            else if (M3u.IsPlaylist(path) && File.Exists(path))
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

    // One sound file holding the whole album is one entry with chapters; a file to a track is a
    // list of entries, named by the sheet.
    private static IEnumerable<QueueItem> Entries(CueAlbum album, string sheet)
    {
        var files = album.Tracks.Select(t => t.File).Distinct(CueSheet.Names).ToList();
        return files.Select(file =>
        {
            var tracks = album.TracksOf(file);
            var title = files.Count == 1 ? album.Title : tracks.Count == 1 ? tracks[0].Title : null;
            return new QueueItem(file, title) { Cue = sheet };
        });
    }
}
