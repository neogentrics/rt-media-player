using System.Text;

namespace ReconMediaPlayer.Core.Suite;

/// <summary>
/// The menu entry for the Linux AppImage, which installs nothing by itself. Written in the
/// person's own folder at each start, so it follows a move. It adds the player to "Open with"
/// and makes it the default for nothing.
/// </summary>
public static class DesktopEntry
{
    public const string Name = "com.recontowers.mediaplayer";

    private const string Types =
        "audio/mpeg;audio/flac;audio/ogg;audio/wav;audio/x-wav;audio/mp4;audio/x-m4a;audio/opus;audio/aac;"
        + "audio/x-ms-wma;audio/x-aiff;audio/x-mpegurl;video/mp4;video/x-matroska;video/webm;video/x-msvideo;"
        + "video/quicktime;video/mpeg;video/x-ms-wmv;video/ogg;";

    public static string Text(string appImage, string icon) => new StringBuilder()
        .Append("[Desktop Entry]\n")
        .Append("Type=Application\n")
        .Append("Name=RT Media Player\n")
        .Append("Comment=Play your music and video\n")
        .Append("Exec=").Append(Quoted(appImage)).Append(" %F\n")
        // The menu leaves the entry out once the file is gone.
        .Append("TryExec=").Append(appImage.Replace("\\", "\\\\")).Append('\n')
        .Append("Icon=").Append(icon.Replace("\\", "\\\\")).Append('\n')
        .Append("Terminal=false\n")
        .Append("Categories=AudioVideo;Player;\n")
        .Append("MimeType=").Append(Types).Append('\n')
        .Append("StartupWMClass=RTMediaPlayer\n")
        .ToString();

    // The Exec key has its own quoting, then the file's escaping of backslashes on top of it.
    private static string Quoted(string path)
    {
        var inner = path.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$").Replace("%", "%%");
        return "\"" + inner.Replace("\\", "\\\\") + "\"";
    }

    /// <summary>Never throws: no menu entry is no reason not to start.</summary>
    public static void Write(string dataHome, string appImage, byte[] icon)
    {
        // A path with a line break can't be written in a desktop file.
        if (appImage.Contains('\n') || appImage.Contains('\r')) return;
        try
        {
            var picture = Path.Combine(dataHome, "icons", Name + ".png");
            if (!File.Exists(picture) || new FileInfo(picture).Length != icon.Length)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(picture)!);
                File.WriteAllBytes(picture, icon);
            }
            var entry = Path.Combine(dataHome, "applications", Name + ".desktop");
            var text = Text(appImage, picture);
            if (File.Exists(entry) && File.ReadAllText(entry) == text) return;
            Directory.CreateDirectory(Path.GetDirectoryName(entry)!);
            File.WriteAllText(entry, text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Read-only home, or full disk.
        }
    }

    /// <summary>XDG_DATA_HOME, or ~/.local/share.</summary>
    public static string DataHome()
    {
        var chosen = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        return string.IsNullOrEmpty(chosen)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share")
            : chosen;
    }
}
