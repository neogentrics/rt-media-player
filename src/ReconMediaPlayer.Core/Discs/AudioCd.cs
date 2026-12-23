using System.Globalization;
using System.Text.RegularExpressions;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>
/// How a track of an Audio CD is written where the app keeps a file's path: "cdda:D:#3" or
/// "cdda:/dev/sr0#3". On a Mac the system shows a disc's tracks as files, so none of this is
/// used there. Only a drive can be named, never a file, so a playlist from somewhere else
/// cannot use this to have the engine open anything.
/// </summary>
public static partial class AudioCd
{
    private const string Start = "cdda:";

    public static bool Is(string? path) => TryParse(path, out _, out _);

    public static string Address(string drive, int track) =>
        FormattableString.Invariant($"{Start}{drive}#{track}");

    public static bool TryParse(string? path, out string drive, out int track)
    {
        drive = "";
        track = 0;
        if (path is null || !path.StartsWith(Start, StringComparison.Ordinal)) return false;
        var mark = path.LastIndexOf('#');
        if (mark <= Start.Length || !int.TryParse(path.AsSpan(mark + 1), NumberStyles.None, CultureInfo.InvariantCulture, out track))
            return false;
        drive = path[Start.Length..mark];
        return track is >= 1 and <= 99 && IsDrive(drive);
    }

    /// <summary>A drive as the systems name them, or the developer's disc image (RMP_DISC_IMAGE).</summary>
    public static bool IsDrive(string drive) => DriveName().IsMatch(drive) || drive == ImageDiscDrives.Chosen;

    /// <summary>The address the engine opens for a disc.</summary>
    public static string EngineAddress(string drive) =>
        drive.Length == 2 && drive[1] == ':' ? $"cdda:///{drive}/"
        : "cdda" + new Uri(drive).AbsoluteUri[4..];

    [GeneratedRegex(@"^([A-Za-z]:|/dev/(sr|scd|cdrom)\d*)$")]
    private static partial Regex DriveName();
}
