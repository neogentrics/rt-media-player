using System.Globalization;
using System.Text;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Discs;

namespace ReconMediaPlayer.Core.Queue;

/// <summary>The parts of a playlist file that are not entries, kept for saving it again.</summary>
public sealed record M3uStyle(
    IReadOnlyList<string> Header,
    IReadOnlyList<string> Trailer,
    string NewLine,
    bool FinalNewLine,
    Encoding Encoding);

public sealed record M3uList(List<QueueItem> Items, M3uStyle Style);

/// <summary>
/// Reads and writes M3U and M3U8 playlists, and PLS, XSPF and WPL ones. A playlist may come from anyone, so reading one
/// never touches the files it names. Entries on the web are kept but not played, and those on
/// another computer only once the person has said yes.
/// </summary>
public static class M3u
{
    private const int MaxBytes = 8 * 1024 * 1024;

    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly Encoding Utf8WithMark = new UTF8Encoding(true, true);

    /// <summary>The kinds of playlist that are read and written, the usual one first.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [".m3u8", ".m3u", ".pls", ".xspf", ".wpl"];

    public static bool IsPlaylist(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>An M3U list keeps its own lines when saved again; the other kinds are written fresh.</summary>
    public static bool IsM3u(string path) => Path.GetExtension(path).ToLowerInvariant() is ".m3u" or ".m3u8";

    private static M3uStyle Fresh => new(["#EXTM3U"], [], Environment.NewLine, true, Utf8);

    /// <exception cref="IOException">The file can't be read or is too big to be a playlist.</exception>
    /// <exception cref="UnauthorizedAccessException">The person may not read it.</exception>
    public static M3uList Read(string path)
    {
        path = Path.GetFullPath(path);
        if (new FileInfo(path).Length > MaxBytes) throw new IOException("Too big to be a playlist.");
        if (!IsM3u(path)) return ReadOther(path);
        var (text, encoding) = Decode(File.ReadAllBytes(path));
        var folder = Path.GetDirectoryName(path)!;

        var newLine = text.Contains("\r\n") ? "\r\n" : "\n";
        var finalNewLine = text.EndsWith('\n');
        var lines = text.Split(newLine).ToList();
        if (finalNewLine) lines.RemoveAt(lines.Count - 1);

        var header = new List<string>();
        var items = new List<QueueItem>();
        var block = new List<string>();
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                // Everything before the first #EXTINF or file belongs to the whole list.
                if (items.Count == 0 && block.Count == 0 && !trimmed.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase))
                    header.Add(line);
                else
                    block.Add(line);
                continue;
            }
            items.Add(Entry(trimmed, line, block, folder));
            block = [];
        }

        return new M3uList(items, new M3uStyle(header, block, newLine, finalNewLine, encoding));
    }

    public static void Write(string path, IEnumerable<QueueItem> items, M3uStyle? style = null)
    {
        path = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(path)!;
        if (!IsM3u(path))
        {
            var entries = items.Select(i => (PathToWrite(i, folder), OneLine(i.Title))).ToList();
            var list = OtherPlaylists.Write(
                Path.GetExtension(path).ToLowerInvariant(), entries, Path.GetFileNameWithoutExtension(path));
            Replace(path, [.. Utf8.GetBytes(list)]);
            return;
        }
        style ??= Fresh;

        var lines = new List<string>(style.Header);
        foreach (var item in items)
        {
            lines.AddRange(item.Lines ?? [string.Create(CultureInfo.InvariantCulture, $"#EXTINF:-1,{OneLine(item.Title)}")]);
            lines.Add(PathToWrite(item, folder));
        }
        lines.AddRange(style.Trailer);

        var text = string.Join(style.NewLine, lines) + (style.FinalNewLine ? style.NewLine : "");
        var encoding = style.Encoding;
        // An old-style list can't hold every letter: switch rather than write question marks.
        if (encoding.GetString(encoding.GetBytes(text)) != text) encoding = Utf8WithMark;

        Replace(path, [.. encoding.GetPreamble(), .. encoding.GetBytes(text)]);
    }

    private static M3uList ReadOther(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        var items = OtherPlaylists
            .Read(Path.GetExtension(path).ToLowerInvariant(), File.ReadAllBytes(path), b => Decode(b).Text)
            .Select(e =>
            {
                var (full, problem, computer) = Resolve(e.Location, folder);
                return new QueueItem(full, e.Title)
                {
                    Problem = problem,
                    Computer = computer,
                    // Kept only for an entry that isn't played, so saving doesn't lose what it said.
                    Written = problem == QueueProblem.None ? null : e.Location,
                    WrittenFrom = folder
                };
            })
            .ToList();
        return new M3uList(items, Fresh);
    }

    // Written beside the target first, so a failure leaves the old playlist as it was.
    private static void Replace(string path, byte[] content)
    {
        var temporary = path + ".saving";
        try
        {
            File.WriteAllBytes(temporary, content);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    internal static (string Text, Encoding Encoding) Decode(byte[] bytes)
    {
        if (bytes.AsSpan().StartsWith(Utf8WithMark.Preamble))
            return (Encoding.UTF8.GetString(bytes.AsSpan(3)), Utf8WithMark);
        try
        {
            return (Utf8.GetString(bytes), Utf8);
        }
        catch (DecoderFallbackException)
        {
            // Older .m3u files use the Western Windows alphabet.
            var western = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
            return (western.GetString(bytes), western);
        }
    }

    private static QueueItem Entry(string value, string line, List<string> block, string folder)
    {
        var title = block
            .Where(l => l.TrimStart().StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase))
            .Select(l => l.IndexOf(',') is var comma and >= 0 ? l[(comma + 1)..].Trim() : "")
            .LastOrDefault();
        var (path, problem, computer) = Resolve(value, folder);
        return new QueueItem(path, title)
        {
            Problem = problem,
            Computer = computer,
            Lines = block,
            Written = line,
            WrittenFrom = folder
        };
    }

    internal static (string Path, QueueProblem Problem, string? Computer) Resolve(string value, string folder)
    {
        // A disc track names a drive and a number, nothing that could be opened elsewhere.
        if (DiscAddress.Is(value)) return (value, QueueProblem.None, null);

        var entry = value;
        if (value.Contains("://"))
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !uri.IsFile)
                return (value, QueueProblem.WebAddress, null);
            entry = uri.IsUnc ? $@"\\{uri.Host}{Uri.UnescapeDataString(uri.AbsolutePath)}" : uri.LocalPath;
        }

        // Merely looking at a network path makes Windows sign in to that computer, so a playlist
        // opens one only on the share it lives on, or after the person says yes. Not even
        // Path.GetFullPath is used before then: on Windows it can look at the disk.
        var network = entry.Replace('/', '\\');
        if (network.StartsWith(@"\??\", StringComparison.Ordinal))
            return (value, QueueProblem.OtherComputer, null);
        if (network.StartsWith(@"\\", StringComparison.Ordinal))
        {
            var share = Share(folder.Replace('/', '\\'));
            if (share is null || !share.Equals(Share(network), StringComparison.OrdinalIgnoreCase))
            {
                var computer = IsPlaylist(network) ? null : ComputerOf(network);
                return computer is null
                    ? (value, QueueProblem.OtherComputer, null)
                    : (network.Replace('\\', Path.DirectorySeparatorChar), QueueProblem.OtherComputer, computer);
            }
        }

        // Playlists made on Windows use backslashes.
        if (Path.DirectorySeparatorChar == '/') entry = entry.Replace('\\', '/');
        try
        {
            var full = Path.GetFullPath(entry, folder);
            return (full, IsPlaylist(full) ? QueueProblem.ListInsideList : QueueProblem.None, null);
        }
        catch (ArgumentException)
        {
            return (value, QueueProblem.None, null); // not a possible file name; playing it will say so
        }
    }

    /// <summary>"\\server\share" of a network path, or null for an ordinary one.</summary>
    private static string? Share(string path)
    {
        if (!path.StartsWith(@"\\", StringComparison.Ordinal)) return null;
        var parts = path[2..].Split('\\');
        if (parts.Length < 2 || parts[0] is "." or "?" || parts.Contains("..")) return null;
        return $@"\\{parts[0]}\{parts[1]}";
    }

    // "\\server\share\file" or "\\?\UNC\server\share\file". Other device paths are never opened.
    private static string? ComputerOf(string network)
    {
        var parts = network[2..].Split('\\');
        if (parts[0] is "?" or ".")
            parts = parts.Length > 2 && parts[1].Equals("UNC", StringComparison.OrdinalIgnoreCase) ? parts[2..] : [];
        return parts.Length >= 3 && parts[0] is not ("" or "." or "?") ? parts[0] : null;
    }

    private static string PathToWrite(QueueItem item, string folder)
    {
        // An address the person pasted is written as it is. Read back, it is not played (see Resolve).
        if (item.Problem == QueueProblem.None && (WebAddress.Is(item.Path) || DiscAddress.Is(item.Path))) return item.Path;
        if (item.Written is not null)
        {
            // As it was written, if it still means the same file from where we save.
            if (item.Problem != QueueProblem.None && item.Problem != QueueProblem.ListInsideList) return item.Written;
            if (Resolve(item.Written.Trim(), folder).Path == item.Path) return item.Written;
        }
        var relative = Path.GetRelativePath(folder, item.Path);
        var inside = !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar);
        return inside ? relative : item.Path;
    }

    private static string OneLine(string text) => text.ReplaceLineEndings(" ");
}
