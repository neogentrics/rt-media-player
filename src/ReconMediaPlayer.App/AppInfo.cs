using System.Reflection;
using System.Runtime.InteropServices;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.App;

/// <summary>What the About window and a bug report say about this copy.</summary>
public static class AppInfo
{
    public const string Name = "RT Media Player";
    public const string Repository = "https://github.com/neogentrics/rt-media-player";
    public const string Website = "https://recontowers.com/apps/rt-media-player/";
    public const string Patreon = "https://www.patreon.com/ReconTowersSoftware";

    /// <summary>The version this was built as, without the commit that follows a "+".</summary>
    public static string Version =>
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";

    /// <summary>The release notes of this version, or the list of releases for a build with no version.</summary>
    public static string ReleaseNotes(string version) =>
        version.Length == 0 ? Repository + "/releases" : $"{Repository}/releases/tag/v{version}";

    public static string Issues => Repository + "/issues/new/choose";

    /// <summary>The licence and the list of open-source parts, as they were at this version.</summary>
    public static string LicenceFile(string version, string file) =>
        $"{Repository}/blob/{(version.Length == 0 ? "main" : "v" + version)}/{file}";

    /// <summary>A few lines a person can paste into a report. No names, paths or ids.</summary>
    public static string Details(string version, bool portable, string? engine) => string.Join('\n',
    [
        $"{Name} {version}{(portable ? " (portable copy)" : "")}",
        $"{RuntimeInformation.FrameworkDescription}, Avalonia {typeof(Avalonia.Application).Assembly.GetName().Version?.ToString(3)}",
        $"VLC engine {engine ?? "not loaded"}",
        $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})"
    ]);
}
