using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Windows;

/// <summary>One value to write, under the person's own "Software" registry key.</summary>
/// <param name="Name">Empty for the key's own value.</param>
public sealed record RegistryEntry(string Key, string Name, string Value);

/// <summary>
/// Puts the app in Windows' "Open with" list and its "Default apps" page, for this person only.
/// It never makes itself the default for anything: that is for the person to choose.
/// </summary>
public static class OpenWith
{
    private const string App = "RT Media Player";
    // What the app was called when it was registered by the first four alphas.
    private const string OldApp = "Recon Media Player";
    private const string Capabilities = @"ReconTowers\ReconMediaPlayer\Capabilities";

    private static readonly (string Id, string Name)[] Kinds =
    [
        ("ReconMediaPlayer.Audio", "Audio file"),
        ("ReconMediaPlayer.Video", "Video file"),
        ("ReconMediaPlayer.Playlist", "Playlist")
    ];

    private static readonly string[] Sounds =
        [".mp3", ".m4a", ".m4b", ".aac", ".flac", ".ogg", ".oga", ".opus", ".wav", ".wma", ".aif", ".aiff", ".mka"];

    private static readonly string[] Playlists = [".m3u", ".m3u8", ".pls", ".xspf", ".wpl", ".cue"];

    public static IReadOnlyList<string> Types { get; } = [.. MediaFiles.Extensions, .. Playlists];

    private static string KindOf(string type) =>
        Playlists.Contains(type) ? Kinds[2].Id : Sounds.Contains(type) ? Kinds[0].Id : Kinds[1].Id;

    // The path is a Windows one even when this is only being checked elsewhere.
    private static string FileName(string exe) => exe[(exe.LastIndexOfAny(['\\', '/']) + 1)..];

    public static IReadOnlyList<RegistryEntry> Entries(string exe)
    {
        var command = $"\"{exe}\" \"%1\"";
        var application = $@"Classes\Applications\{FileName(exe)}";
        var entries = new List<RegistryEntry>
        {
            new(application, "FriendlyAppName", App),
            new($@"{application}\shell\open\command", "", command),
            new(Capabilities, "ApplicationName", App),
            new(Capabilities, "ApplicationDescription", "Plays your music and video."),
            new("RegisteredApplications", App, $@"Software\{Capabilities}")
        };
        foreach (var (id, name) in Kinds)
        {
            entries.Add(new($@"Classes\{id}", "", name));
            entries.Add(new($@"Classes\{id}\DefaultIcon", "", $"\"{exe}\",0"));
            entries.Add(new($@"Classes\{id}\shell\open\command", "", command));
        }
        foreach (var type in Types)
        {
            // A name in this list is an offer. The type's own value, which decides what opens
            // it, is left alone.
            entries.Add(new($@"Classes\{type}\OpenWithProgids", KindOf(type), ""));
            entries.Add(new($@"{application}\SupportedTypes", type, ""));
            entries.Add(new($@"{Capabilities}\FileAssociations", type, KindOf(type)));
        }
        return entries;
    }

    /// <summary>
    /// The names below are the same for every install of the app: the old one (kept for people who
    /// already had an alpha) and the new one register the same ones, so an update in place never
    /// leaves a dead entry, and whichever started last is what opens files. Each also has its
    /// own entry under Applications, named after its program file.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static void Register(RegistryKey software, string exe)
    {
        using (var registered = software.OpenSubKey("RegisteredApplications", writable: true))
            registered?.DeleteValue(OldApp, throwOnMissingValue: false);
        foreach (var entry in Entries(exe))
        {
            using var key = software.CreateSubKey(entry.Key);
            key.SetValue(entry.Name, entry.Value);
        }
    }

    /// <summary>Takes out what <see cref="Register"/> put in, and nothing else.</summary>
    [SupportedOSPlatform("windows")]
    public static void Unregister(RegistryKey software, string exe)
    {
        software.DeleteSubKeyTree($@"Classes\Applications\{FileName(exe)}", throwOnMissingSubKey: false);
        // Another install of the app may be the one that opens files now. Leave that alone.
        using (var open = software.OpenSubKey($@"Classes\{Kinds[0].Id}\shell\open\command"))
            if (open?.GetValue("") is string command && command != $"\"{exe}\" \"%1\"") return;
        foreach (var type in Types)
        {
            using var key = software.OpenSubKey($@"Classes\{type}\OpenWithProgids", writable: true);
            key?.DeleteValue(KindOf(type), throwOnMissingValue: false);
        }
        using (var registered = software.OpenSubKey("RegisteredApplications", writable: true))
        {
            registered?.DeleteValue(App, throwOnMissingValue: false);
            registered?.DeleteValue(OldApp, throwOnMissingValue: false);
        }
        foreach (var (id, _) in Kinds) software.DeleteSubKeyTree($@"Classes\{id}", throwOnMissingSubKey: false);
        software.DeleteSubKeyTree(@"ReconTowers\ReconMediaPlayer", throwOnMissingSubKey: false);
    }

    /// <summary>Adds or removes it for the person running this, and tells Windows to look again.</summary>
    [SupportedOSPlatform("windows")]
    public static void Apply(bool register, string exe)
    {
        using var software = Registry.CurrentUser.CreateSubKey("Software");
        if (register) Register(software, exe);
        else Unregister(software, exe);
        const int associationsChanged = 0x08000000;
        SHChangeNotify(associationsChanged, 0, IntPtr.Zero, IntPtr.Zero);
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr first, IntPtr second);
}
