using System.Text.Json;
using ReconMediaPlayer.Core.Suite;

namespace ReconMediaPlayer.Core.Tests;

public sealed class InstalledFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Written => Path.Combine(_folder, "installed", "rt-media-player.json");

    [Fact]
    public void ItSaysWhatTheOtherAppsExpect()
    {
        InstalledFile.Write(_folder, "/opt/player/RTMediaPlayer", "1.0.0");
        InstalledFile.Write(_folder, "/opt/player/RTMediaPlayer", "1.0.1"); // each start writes it again

        using var json = JsonDocument.Parse(File.ReadAllText(Written));
        var said = json.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ToString());
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["id"] = "rt-media-player",
                ["name"] = "RT Media Player",
                ["version"] = "1.0.1",
                ["launch"] = "/opt/player/RTMediaPlayer",
                ["protocol"] = "1"
            },
            said);
        Assert.Single(Directory.GetFiles(Path.Combine(_folder, "installed"))); // no drafts left
    }

    [Fact]
    public void UninstallingTakesOnlyOurFileAway()
    {
        InstalledFile.Write(_folder, "/opt/player/RTMediaPlayer", "1.0.0");
        var other = Path.Combine(_folder, "installed", "rt-markdown-reader.json");
        File.WriteAllText(other, "{}");

        InstalledFile.Remove(_folder);
        InstalledFile.Remove(_folder); // twice does no harm

        Assert.False(File.Exists(Written));
        Assert.True(File.Exists(other));
    }

    [Theory]
    [InlineData("/opt/player/RTMediaPlayer", null, null, "/opt/player/RTMediaPlayer")]
    [InlineData("/Applications/RT Media Player.app/Contents/MacOS/RTMediaPlayer", null, null, "/Applications/RT Media Player.app")]
    [InlineData("/tmp/.mount_x/usr/bin/RTMediaPlayer", "/home/me/Player.AppImage", "/tmp/.mount_x", "/home/me/Player.AppImage")]
    // Started by another app that is an AppImage: its variables are not ours.
    [InlineData("/opt/player/RTMediaPlayer", "/home/me/Other.AppImage", "/tmp/.mount_y", "/opt/player/RTMediaPlayer")]
    [InlineData("/usr/bin/dotnet", null, null, null)]
    public void LaunchIsWhatAPersonWouldRun(string program, string? appImage, string? appDir, string? expected) =>
        Assert.Equal(expected, InstalledFile.Launch(program, appImage, appDir));

    [Fact]
    public void TheFolderIsTheOneTheSuiteShares() =>
        Assert.EndsWith(Path.Combine("Recon Towers", "app-link"), InstalledFile.AppLinkFolder());
}
