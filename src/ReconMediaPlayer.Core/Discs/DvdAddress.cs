using System.Globalization;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>
/// How a video on a DVD is written where the app keeps a file's path: "dvd:D:\#2" or
/// "dvd:/media/me/FILM#2". Number 0 is the disc from the start, with its menus. Only a drive or folder on this computer can be named, never another
/// computer, so a playlist from somewhere else can't use it to make this one look there.
/// </summary>
public static class DvdAddress
{
    private const string Start = "dvd:";

    public static bool Is(string? path) => TryParse(path, out _, out _);

    public static string Address(string root, int title) => FormattableString.Invariant($"{Start}{root}#{title}");

    public static bool TryParse(string? path, out string root, out int title)
    {
        root = "";
        title = 0;
        if (path is null || !path.StartsWith(Start, StringComparison.Ordinal)) return false;
        var mark = path.LastIndexOf('#');
        if (mark <= Start.Length || !int.TryParse(path.AsSpan(mark + 1), NumberStyles.None, CultureInfo.InvariantCulture, out title))
            return false;
        root = path[Start.Length..mark];
        return title is >= 0 and <= 99 && Path.IsPathFullyQualified(root)
            && !root.Replace('/', '\\').StartsWith(@"\\", StringComparison.Ordinal);
    }
}

/// <summary>A path that names something on a disc rather than a file.</summary>
public static class DiscAddress
{
    public static bool Is(string? path) => AudioCd.Is(path) || DvdAddress.Is(path);
}
