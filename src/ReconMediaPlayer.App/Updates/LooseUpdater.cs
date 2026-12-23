using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using Velopack;

namespace ReconMediaPlayer.App.Updates;

/// <summary>
/// For a copy that can't replace itself (the Linux .deb, .rpm and .tar.gz, and an AppImage in a
/// folder this person can't write to): it looks at the project's releases and, when there is a
/// newer one, offers the download page.
/// </summary>
public sealed class LooseUpdater(string version, Func<Task<string>>? releases = null) : IUpdater
{
    public const string Page = "https://github.com/neogentrics/rt-media-player/releases";

    /// <summary>Put beside the program by scripts/pack-linux-packages.sh, so a developer's build never asks.</summary>
    public const string Marker = "release-copy.txt";

    /// <summary>The version the marker names, or null for a copy without one.</summary>
    public static LooseUpdater? Marked(string folder)
    {
        try
        {
            var marker = Path.Combine(folder, Marker);
            return File.Exists(marker) && SemanticVersion.TryParse(File.ReadAllText(marker).Trim(), out var v)
                ? new LooseUpdater(v.ToString())
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Null when the installed updater can do the job itself.</summary>
    /// <param name="installed">The installed version, or null for a copy that wasn't installed.</param>
    /// <param name="appImage">The APPIMAGE variable, set when running from an AppImage.</param>
    public static LooseUpdater? ForThisCopy(string? installed, string? appImage) =>
        installed is null || string.IsNullOrEmpty(appImage) || CanWriteBeside(appImage) ? null : new LooseUpdater(installed);

    private static bool CanWriteBeside(string file)
    {
        try
        {
            var probe = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, $".rt-write-{Environment.ProcessId}");
            using (File.Create(probe, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public string? Version => version;

    public bool ByHand => true;

    public async Task<string?> FetchAsync()
    {
        var list = await (releases ?? Fetch)();
        return Newer(version, list);
    }

    /// <summary>The newest published version above this one. Test builds only for a test build.</summary>
    public static string? Newer(string current, string json)
    {
        var mine = SemanticVersion.Parse(current);
        SemanticVersion? best = null;
        using var list = JsonDocument.Parse(json);
        foreach (var release in list.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draft) && draft.GetBoolean()) continue;
            var tag = release.GetProperty("tag_name").GetString() ?? "";
            if (!SemanticVersion.TryParse(tag.TrimStart('v'), out var found)) continue;
            if (found.IsPrerelease && !mine.IsPrerelease) continue;
            if (found > mine && (best is null || found > best)) best = found;
        }
        return best?.ToString();
    }

    private static async Task<string> Fetch()
    {
        using var web = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        web.DefaultRequestHeaders.UserAgent.ParseAdd("RTMediaPlayer");
        return await web.GetStringAsync("https://api.github.com/repos/neogentrics/rt-media-player/releases?per_page=30");
    }

    // Always the same address, whatever the answer from the web said.
    public void RestartAndInstall()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Page) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            // No browser to open it in.
        }
    }

    public void InstallAfterExit() { }

    public bool ClosesApp => false;
}
