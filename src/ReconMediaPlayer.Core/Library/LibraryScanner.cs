using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Library;

/// <summary>Reads the library's folders. Only ever reads: no file of the person's is changed.</summary>
public static class LibraryScanner
{
    private static readonly string[] Video =
        [".mp4", ".m4v", ".mkv", ".webm", ".avi", ".mov", ".wmv", ".mpg", ".mpeg", ".ts", ".m2ts", ".flv", ".ogv", ".3gp", ".vob"];

    public static bool IsVideo(string path) => Video.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// What the folders hold now. A file that hasn't changed since last time isn't read again. A
    /// folder that can't be reached keeps what it had, so a drive that is unplugged loses nothing.
    /// </summary>
    /// <param name="progress">Told how many files have been looked at.</param>
    public static List<LibraryItem> Scan(
        IReadOnlyList<string> folders, IReadOnlyList<LibraryItem> before,
        Action<int>? progress = null, CancellationToken cancel = default)
    {
        var known = new Dictionary<string, LibraryItem>(MediaLibrary.PathComparer);
        foreach (var item in before) known.TryAdd(item.Path, item);
        var found = new Dictionary<string, LibraryItem>(MediaLibrary.PathComparer);
        var looked = 0;

        foreach (var folder in folders)
        {
            var kept = before.Where(i => MediaLibrary.PathComparer.Equals(i.Folder, folder));
            if (!Directory.Exists(folder))
            {
                foreach (var item in kept) found.TryAdd(item.Path, item);
                continue;
            }
            try
            {
                foreach (var path in Files(folder))
                {
                    cancel.ThrowIfCancellationRequested();
                    if (!found.ContainsKey(path) && Read(path, folder, known.GetValueOrDefault(path)) is { } item)
                        found.Add(path, item);
                    progress?.Invoke(++looked);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Lost part way: what wasn't reached stays as it was.
                foreach (var item in kept) found.TryAdd(item.Path, item);
            }
        }
        return [.. found.Values];
    }

    private static IEnumerable<string> Files(string folder) =>
        Directory.EnumerateFiles(folder, "*", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint
        }).Where(MediaFiles.IsMedia);

    private static LibraryItem? Read(string path, string folder, LibraryItem? before)
    {
        var file = new FileInfo(path);
        if (!file.Exists) return null;
        var (size, modified) = (file.Length, file.LastWriteTimeUtc.Ticks);
        if (before is not null && before.Size == size && before.Modified == modified) return before with { Folder = folder };

        var tags = MediaTags.Read(path);
        return new LibraryItem
        {
            Path = path,
            Folder = folder,
            Title = tags.Title ?? Path.GetFileNameWithoutExtension(path),
            Artist = tags.Artist,
            AlbumArtist = tags.AlbumArtist,
            Album = tags.Album,
            Genre = tags.Genre,
            Year = tags.Year,
            Track = tags.Track,
            Disc = tags.Disc,
            Seconds = tags.Length.TotalSeconds,
            IsVideo = IsVideo(path),
            Size = size,
            Modified = modified,
            Added = before?.Added ?? DateTime.UtcNow
        };
    }
}
