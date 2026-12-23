using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Suite;

namespace ReconMediaPlayer.Core.Tests;

public sealed class UnixInstallTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-unix-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void VlcIsFoundInTheFirstApplicationsFolderThatHasIt()
    {
        var system = Path.Combine(_folder, "Applications");
        var own = Path.Combine(_folder, "home", "Applications");
        Assert.Null(MacVlc.Find(system, own));

        var macOs = Path.Combine(own, "VLC.app", "Contents", "MacOS");
        Directory.CreateDirectory(Path.Combine(macOs, "lib"));
        Assert.Equal(macOs, MacVlc.Find(system, own));
    }

    [Fact]
    public void TheMenuEntryStartsTheAppImageWithTheFilesGivenToIt()
    {
        var text = DesktopEntry.Text("/home/a b/RT $1.AppImage", "/home/a b/icon.png");

        Assert.Contains("\nExec=\"/home/a b/RT \\\\$1.AppImage\" %F\n", text);
        Assert.Contains("\nTryExec=/home/a b/RT $1.AppImage\n", text);
        Assert.Contains("audio/flac;", text);
    }

    [Fact]
    public void TheMenuEntryIsWrittenAndFollowsAMove()
    {
        DesktopEntry.Write(_folder, "/one/player.AppImage", [1, 2, 3]);
        DesktopEntry.Write(_folder, "/two/player.AppImage", [1, 2, 3]);

        var entry = File.ReadAllText(Path.Combine(_folder, "applications", DesktopEntry.Name + ".desktop"));
        Assert.Contains("/two/player.AppImage", entry);
        Assert.DoesNotContain("/one/", entry);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(_folder, "icons", DesktopEntry.Name + ".png")));
    }
}
