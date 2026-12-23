using System.Globalization;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Queue;

/// <summary>One track of a cue sheet: where in which file it starts.</summary>
public sealed record CueTrack(string File, string? Title, string? Performer, TimeSpan Start);

/// <param name="Title">The album's name, or the cue sheet's own.</param>
public sealed record CueAlbum(string Title, string? Performer, IReadOnlyList<CueTrack> Tracks)
{
    public IReadOnlyList<CueTrack> TracksOf(string file) =>
        Tracks.Where(t => CueSheet.Names.Equals(t.File, file)).OrderBy(t => t.Start).ToList();
}

/// <summary>
/// Reads .cue sheets. A sheet may come from anyone, so reading one never touches anything but
/// files beside it or named on this computer: web and network entries are left out.
/// </summary>
public static class CueSheet
{
    public const string Extension = ".cue";

    private const int MaxBytes = 1024 * 1024;
    private const int MaxTracks = 999;

    internal static StringComparer Names =>
        OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

    public static bool IsCue(string path) =>
        Path.GetExtension(path).Equals(Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>Null when the sheet names no sound file that can be found.</summary>
    /// <exception cref="IOException">The sheet can't be read or is too big to be one.</exception>
    /// <exception cref="UnauthorizedAccessException">The person may not read it.</exception>
    public static CueAlbum? Read(string path)
    {
        path = Path.GetFullPath(path);
        if (new FileInfo(path).Length > MaxBytes) throw new IOException("Too big to be a cue sheet.");
        var folder = Path.GetDirectoryName(path)!;

        string? album = null, performer = null, file = null, title = null, by = null;
        TimeSpan? start = null;
        var inTrack = false;
        var tracks = new List<CueTrack>();

        void Finish()
        {
            if (inTrack && file is not null && start is { } at && tracks.Count < MaxTracks)
                tracks.Add(new CueTrack(file, title, by, at));
            (inTrack, title, by, start) = (false, null, null, null);
        }

        foreach (var raw in M3u.Decode(File.ReadAllBytes(path)).Text.Split('\n'))
        {
            var line = raw.Trim();
            var space = line.IndexOf(' ');
            if (space < 0) continue;
            var (word, rest) = (line[..space].ToUpperInvariant(), line[(space + 1)..].Trim());
            switch (word)
            {
                case "FILE":
                    Finish();
                    file = Find(Quoted(rest, dropKind: true), folder);
                    break;
                case "TRACK":
                    Finish();
                    inTrack = rest.EndsWith("AUDIO", StringComparison.OrdinalIgnoreCase);
                    break;
                case "TITLE":
                    if (inTrack) title = Text(rest);
                    else album = Text(rest);
                    break;
                case "PERFORMER":
                    if (inTrack) by = Text(rest);
                    else performer = Text(rest);
                    break;
                case "INDEX":
                    // Index 01 is where a track starts; 00 is the silence before it.
                    var parts = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 2 && int.TryParse(parts[0], out var number) && number == 1) start = Time(parts[1]);
                    break;
            }
        }
        Finish();

        return tracks.Count == 0 ? null
            : new CueAlbum(album ?? Path.GetFileNameWithoutExtension(path), performer, tracks);
    }

    /// <summary>The sheet lying beside a file under the same name, when it really is about that file.</summary>
    public static string? Beside(string file)
    {
        try
        {
            foreach (var candidate in new[] { Path.ChangeExtension(file, Extension), file + Extension })
                if (File.Exists(candidate) && Read(candidate) is { } album && album.TracksOf(Path.GetFullPath(file)).Count > 0)
                    return candidate;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
        return null;
    }

    // Sheets often name the .wav they were made from, when what is left is a .flac of the same name.
    private static string? Find(string name, string folder)
    {
        if (name.Length == 0) return null;
        var (full, problem, _) = M3u.Resolve(name, folder);
        if (problem != QueueProblem.None) return null;
        try
        {
            if (File.Exists(full)) return MediaFiles.IsMedia(full) ? full : null;
            return MediaFiles.Extensions.Select(e => Path.ChangeExtension(full, e)).FirstOrDefault(File.Exists);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static string Quoted(string value, bool dropKind)
    {
        if (value.StartsWith('"'))
        {
            var end = value.LastIndexOf('"');
            return end > 0 ? value[1..end] : "";
        }
        // Unquoted: the last word of a FILE line is its kind (WAVE, MP3).
        var space = value.LastIndexOf(' ');
        return dropKind && space > 0 ? value[..space] : value;
    }

    private static string? Text(string value)
    {
        var text = Quoted(value, dropKind: false).Replace("\0", "").Trim();
        return text.Length == 0 ? null : text.Length > 300 ? text[..300] : text;
    }

    // minutes:seconds:frames, 75 frames to the second.
    private static TimeSpan? Time(string value)
    {
        var parts = value.Split(':');
        if (parts.Length != 3) return null;
        var numbers = new int[3];
        for (var i = 0; i < 3; i++)
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i])) return null;
        return numbers[0] > 100_000 || numbers[1] > 59 || numbers[2] > 74
            ? null
            : TimeSpan.FromSeconds(numbers[0] * 60 + numbers[1] + numbers[2] / 75.0);
    }
}
