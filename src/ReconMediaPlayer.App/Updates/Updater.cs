using System.Diagnostics;
using Velopack;
using Velopack.Logging;
using Velopack.Sources;

namespace ReconMediaPlayer.App.Updates;

/// <summary>What the window needs to know about updating.</summary>
public interface IUpdater
{
    /// <summary>The installed version, or null for a copy that doesn't update itself.</summary>
    string? Version { get; }

    /// <summary>A copy unpacked from the portable zip, with no installer behind it.</summary>
    bool Portable => false;

    /// <summary>A copy that can't replace itself: the notice opens the download page instead.</summary>
    bool ByHand => false;

    /// <summary>Why no newer version is offered, when that is on purpose.</summary>
    string? Why => null;

    /// <summary>Looks for a newer version and downloads it. Its number once ready, else null.</summary>
    Task<string?> FetchAsync();

    void RestartAndInstall();

    /// <summary>False when <see cref="RestartAndInstall"/> leaves the app open, as opening a download page does.</summary>
    bool ClosesApp => true;

    /// <summary>Installs what is ready once the app has closed, without starting it again.</summary>
    void InstallAfterExit();
}

/// <summary>
/// Updates an installed copy from the project's releases. No update channel is set: with one,
/// an updater can stop finding normal releases. Instead what is offered is filtered here.
/// </summary>
public sealed class Updater : IUpdater
{
    private const string Repository = "https://github.com/neogentrics/rt-media-player";

    private readonly UpdateManager? _manager;
    private VelopackAsset? _ready;

    /// <param name="testFeed">A folder or address to update from instead, for proving it works.</param>
    public Updater(string? testFeed = null)
    {
        try
        {
            // First only to ask what is installed.
            var installed = new UpdateManager(new SimpleFileSource(new DirectoryInfo(AppContext.BaseDirectory)));
            if (!installed.IsInstalled || installed.CurrentVersion is not { } version) return;
            Version = version.ToString();
            // Only Windows has a portable zip to tell apart; an AppImage is the normal Linux copy.
            Portable = OperatingSystem.IsWindows() && installed.IsPortable;
            _manager = new UpdateManager(new ForThisBuild(SourceFor(testFeed, version.IsPrerelease), version.IsPrerelease));
        }
        catch (Exception)
        {
            // A copy that wasn't installed, such as a build run from a folder.
        }
    }

    public string? Version { get; }

    public bool Portable { get; }

    private static IUpdateSource SourceFor(string? testFeed, bool testBuild)
    {
        if (!string.IsNullOrEmpty(testFeed))
            return testFeed.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? new SimpleWebSource(testFeed)
                : new SimpleFileSource(new DirectoryInfo(testFeed));
        // The newest normal release has an address of its own, however many test builds came
        // after it. A test build reads the list, which has both.
        return testBuild
            ? new GithubSource(Repository, null, true)
            : new SimpleWebSource(Repository + "/releases/latest/download");
    }

    public async Task<string?> FetchAsync()
    {
        if (_manager is null) return null;
        var found = await _manager.CheckForUpdatesAsync();
        if (found is not null)
        {
            await _manager.DownloadUpdatesAsync(found);
            _ready = found.TargetFullRelease;
        }
        // Or one downloaded last time and not yet installed.
        _ready ??= _manager.UpdatePendingRestart;
        return _ready?.Version.ToString();
    }

    public void RestartAndInstall()
    {
        if (_ready is not null) _manager?.ApplyUpdatesAndRestart(_ready);
    }

    public void InstallAfterExit()
    {
        if (_ready is null) return;
        // Installing closes every copy, and another window may be in the middle of playing.
        using var me = Process.GetCurrentProcess();
        if (Process.GetProcessesByName(me.ProcessName).Length > 1) return;
        _manager?.WaitExitThenApplyUpdates(_ready, silent: true, restart: false);
    }
}

/// <summary>Normal releases are always offered; test builds only to a test build.</summary>
public sealed class ForThisBuild(IUpdateSource source, bool testBuild) : IUpdateSource
{
    public async Task<VelopackAssetFeed> GetReleaseFeed(
        IVelopackLogger logger, string? appId, string channel, Guid? stagingId = null, VelopackAsset? latestLocalRelease = null)
    {
        var feed = await source.GetReleaseFeed(logger, appId, channel, stagingId, latestLocalRelease);
        if (!testBuild) feed.Assets = feed.Assets.Where(a => !a.Version.IsPrerelease).ToArray();
        return feed;
    }

    public Task DownloadReleaseEntry(
        IVelopackLogger logger, VelopackAsset releaseEntry, string localFile, Action<int> progress,
        CancellationToken cancelToken = default) =>
        source.DownloadReleaseEntry(logger, releaseEntry, localFile, progress, cancelToken);
}
