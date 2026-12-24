namespace ReconMediaPlayer.Core.Playback;

/// <summary>Turns what the person opened or dropped into a list of files to play.</summary>
public static class MediaFiles
{
    private static readonly string[] SoundOnly =
        [".mp3", ".m4a", ".m4b", ".aac", ".flac", ".ogg", ".oga", ".opus", ".wav", ".wma", ".aif", ".aiff", ".mka"];

    private static readonly string[] WithPicture =
        [".mp4", ".m4v", ".mkv", ".webm", ".avi", ".mov", ".wmv", ".mpg", ".mpeg", ".ts", ".m2ts", ".flv", ".ogv", ".3gp", ".vob"];

    public static IReadOnlyList<string> Extensions { get; } = [.. SoundOnly, .. WithPicture];

    public static bool IsSound(string path) =>
        SoundOnly.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static bool IsMedia(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Files are taken as they are (the person chose them). Folders give their media files,
    /// including those in folders inside, in name order.
    /// </summary>
    public static List<string> Expand(IEnumerable<string> paths)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint
        };
        var files = new List<string>();
        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                files.AddRange(Directory.EnumerateFiles(path, "*", options)
                    .Where(IsMedia)
                    .Order(Queue.NaturalOrder.Instance));
            }
            else if (File.Exists(path))
            {
                files.Add(path);
            }
        }
        return files;
    }
}
