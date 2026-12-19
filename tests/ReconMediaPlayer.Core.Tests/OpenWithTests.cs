using Microsoft.Win32;
using ReconMediaPlayer.Core.Windows;

namespace ReconMediaPlayer.Core.Tests;

public class OpenWithTests
{
    private const string Exe = @"C:\Apps\RT Media Player\ReconMediaPlayer.exe";

    [Fact]
    public void ItOffersItselfAndTakesOverNothing()
    {
        var entries = OpenWith.Entries(Exe);

        foreach (var type in new[] { ".mp3", ".mkv", ".m3u8" })
        {
            Assert.Contains(entries, e => e.Key == $@"Classes\{type}\OpenWithProgids");
            // Writing to the type's own key is what would make it the default.
            Assert.DoesNotContain(entries, e => e.Key == $@"Classes\{type}");
        }
        Assert.DoesNotContain(entries, e => e.Key.Contains("UserChoice"));
        Assert.Contains(entries, e => e.Key == @"Classes\ReconMediaPlayer.Audio\shell\open\command"
                                      && e.Value == $"\"{Exe}\" \"%1\"");
        Assert.Contains(entries, e => e.Key == @"Classes\Applications\ReconMediaPlayer.exe\SupportedTypes");
    }

    [Fact]
    public void OnWindowsItGoesInAndComesOutLeavingOthersAlone()
    {
        if (!OperatingSystem.IsWindows()) return;
        // A made-up "Software" key, so the real settings of this computer are not touched.
        var name = $@"Software\ReconMediaPlayerTest-{Guid.NewGuid():N}";
        using var software = Registry.CurrentUser.CreateSubKey(name);
        try
        {
            using (var other = software.CreateSubKey(@"Classes\.mp3")) other.SetValue("", "Other.Player");
            using (var other = software.CreateSubKey(@"Classes\.mp3\OpenWithProgids")) other.SetValue("Other.Player", "");

            OpenWith.Register(software, Exe);

            using (var type = software.OpenSubKey(@"Classes\.mp3")!)
                Assert.Equal("Other.Player", type.GetValue(""));
            using (var offers = software.OpenSubKey(@"Classes\.mp3\OpenWithProgids")!)
                Assert.Contains("ReconMediaPlayer.Audio", offers.GetValueNames());

            OpenWith.Unregister(software, Exe);

            using (var offers = software.OpenSubKey(@"Classes\.mp3\OpenWithProgids")!)
                Assert.Equal(["Other.Player"], offers.GetValueNames());
            Assert.Null(software.OpenSubKey(@"Classes\ReconMediaPlayer.Audio"));
            Assert.Null(software.OpenSubKey(@"Classes\Applications\ReconMediaPlayer.exe"));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void TwoInstallsShareTheNamesAndTheLastOneOpensFiles()
    {
        if (!OperatingSystem.IsWindows()) return;
        const string other = @"C:\Apps\RT Media Player\RTMediaPlayer.exe";
        var name = $@"Software\ReconMediaPlayerTest-{Guid.NewGuid():N}";
        using var software = Registry.CurrentUser.CreateSubKey(name);
        try
        {
            OpenWith.Register(software, Exe);
            OpenWith.Register(software, other); // started last: opens files
            using (var open = software.OpenSubKey(@"Classes\ReconMediaPlayer.Audio\shell\open\command")!)
                Assert.Equal($"\"{other}\" \"%1\"", open.GetValue(""));

            OpenWith.Unregister(software, Exe); // the one that is not in use goes: nothing shared is lost
            Assert.Null(software.OpenSubKey(@"Classes\Applications\ReconMediaPlayer.exe"));
            Assert.NotNull(software.OpenSubKey(@"Classes\Applications\RTMediaPlayer.exe"));
            Assert.NotNull(software.OpenSubKey(@"Classes\ReconMediaPlayer.Audio"));

            OpenWith.Unregister(software, other);
            Assert.Null(software.OpenSubKey(@"Classes\ReconMediaPlayer.Audio"));
            Assert.Null(software.OpenSubKey(@"Classes\Applications\RTMediaPlayer.exe"));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
        }
    }
}
