using System.Text.Json;

namespace ReconMediaPlayer.Core.Suite;

/// <summary>
/// Says this app is here, so the other Recon apps can find it while it is closed:
/// installed/rt-media-player.json in the suite's App Link folder, in the shape the other apps
/// write (docs/app-link.md in RT Markdown Reader, "The installed list"). It holds no secrets.
/// App Link itself, apps talking to each other, is not part of this.
/// </summary>
public static class InstalledFile
{
    public const string Id = "rt-media-player";

    /// <summary>The folder the Recon apps share on this computer, for this person.</summary>
    public static string AppLinkFolder()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string config;
        if (OperatingSystem.IsWindows()) config = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        else if (OperatingSystem.IsMacOS()) config = Path.Combine(home, "Library", "Application Support");
        else
        {
            var chosen = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            config = string.IsNullOrEmpty(chosen) ? Path.Combine(home, ".config") : chosen;
        }
        return Path.Combine(config, "Recon Towers", "app-link");
    }

    /// <summary>
    /// What a person runs to start the app: the program, or the whole .app on a Mac, or the
    /// AppImage. Null when this is not a program of its own (run by a developer through dotnet).
    /// </summary>
    /// <param name="appImage">The APPIMAGE and APPDIR variables an AppImage sets.</param>
    public static string? Launch(string? program, string? appImage = null, string? appDir = null)
    {
        if (program is null || Path.GetFileNameWithoutExtension(program) == "dotnet") return null;
        // The variables are inherited, so they only count when this program is inside that image.
        if (!string.IsNullOrEmpty(appImage) && !string.IsNullOrEmpty(appDir)
            && program.StartsWith(appDir.TrimEnd('/') + "/", StringComparison.Ordinal))
            return appImage;
        var bundle = program.IndexOf(".app/Contents/", StringComparison.Ordinal);
        return bundle < 0 ? program : program[..(bundle + ".app".Length)];
    }

    /// <summary>Never throws: not being found by another app is no reason not to start.</summary>
    public static void Write(string appLinkFolder, string launch, string version)
    {
        var file = At(appLinkFolder);
        var json = JsonSerializer.Serialize(new { id = Id, name = "RT Media Player", version, launch, protocol = 1 });
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            // Written beside it and moved into place, so nobody reads half a file.
            var draft = $"{file}.{Environment.ProcessId}.tmp";
            File.WriteAllText(draft, json);
            File.Move(draft, file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static void Remove(string appLinkFolder)
    {
        try
        {
            File.Delete(At(appLinkFolder));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string At(string appLinkFolder) => Path.Combine(appLinkFolder, "installed", Id + ".json");
}
