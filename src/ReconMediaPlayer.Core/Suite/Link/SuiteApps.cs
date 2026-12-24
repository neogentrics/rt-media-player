using System.Diagnostics;
using System.Text.Json;

namespace ReconMediaPlayer.Core.Suite.Link;

/// <summary>One of the Recon Towers apps, as every app's Apps panel lists it.</summary>
public sealed record SuiteApp(string Id, string Name, string About, string Page);

/// <summary>
/// The shared list (docs/app-suite.md in RT Markdown Reader, without this app), and finding and
/// opening an installed one.
/// </summary>
public static class SuiteApps
{
    private const string Store = "https://recontowers.com/projects/";

    public static IReadOnlyList<SuiteApp> All { get; } =
    [
        new("rt-markdown-reader", "RT Markdown Reader", "Read, edit, listen to and publish documents", Store),
        new("rt-story-tracker", "RT Story Tracker", "Write the book, and keep the story bible", Store + "storytracker/"),
        new("rt-author-desk", "RT Author Desk", "Catalog, accounts, launches and royalties", Store),
        new("rt-press", "RT Press", "Designed print interiors and cover wraps", Store),
        new("rt-audio-studio", "RT Audio Studio", "Audiobooks and podcasts", Store),
        new("recon-browser", "Recon Browser", "A browser for research, which sends clips to your story", Store)
    ];

    /// <summary>
    /// What would be run to open an app, from the installed list; null when it is not installed.
    /// Any program running as this person can write that list, so only a suite app's own file is
    /// read, and only a real program on this computer is taken.
    /// </summary>
    public static string? Installed(string appLinkFolder, string id)
    {
        if (All.All(a => a.Id != id)) return null;
        try
        {
            var file = new FileInfo(Path.Combine(appLinkFolder, "installed", id + ".json"));
            if (!file.Exists || file.Length > 64 * 1024) return null;
            using var info = JsonDocument.Parse(File.ReadAllText(file.FullName));
            var launch = LinkWire.Text(info.RootElement, "launch");
            return LinkWire.Text(info.RootElement, "id") == id && Program(launch) ? launch : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static bool Program(string? launch)
    {
        if (string.IsNullOrEmpty(launch) || !Path.IsPathFullyQualified(launch)
            || launch.StartsWith(@"\\", StringComparison.Ordinal) || launch.StartsWith("//", StringComparison.Ordinal)) return false;
        if (OperatingSystem.IsWindows()) return launch.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(launch);
        if (OperatingSystem.IsMacOS() && launch.EndsWith(".app", StringComparison.Ordinal)) return Directory.Exists(launch);
        return File.Exists(launch);
    }

    /// <summary>Starts it with no arguments and no shell. Only because the person just asked.</summary>
    public static bool Open(string launch)
    {
        if (!Program(launch)) return false;
        var bundle = OperatingSystem.IsMacOS() && Directory.Exists(launch);
        var start = new ProcessStartInfo(bundle ? "/usr/bin/open" : launch) { UseShellExecute = false };
        if (bundle) start.ArgumentList.Add(launch);
        try
        {
            using var process = Process.Start(start);
            return process is not null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return false;
        }
    }
}
