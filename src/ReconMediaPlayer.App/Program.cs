using Avalonia;
using ReconMediaPlayer.App.Updates;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.Core.Suite;
using ReconMediaPlayer.Core.Windows;
using System;
using System.Reflection;
using Velopack;

namespace ReconMediaPlayer.App;

internal class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Must come first: the installer and updater start the app to do their own jobs.
        // Installing by itself at start-up is off, because that would close another window
        // that is playing; updates go in on request or when the app is closed.
        var installer = VelopackApp.Build().SetAutoApplyOnStartup(false);
        if (OperatingSystem.IsWindows())
        {
            installer
                .OnAfterInstallFastCallback(_ => { Offer(true); Announce(); })
                .OnAfterUpdateFastCallback(_ => { Offer(true); Announce(); })
                .OnBeforeUninstallFastCallback(_ => { Offer(false); InstalledFile.Remove(InstalledFile.AppLinkFolder()); });
        }
        installer.Run();

        // Updates an installed copy now and closes, without a window.
        if (args is ["--update"])
        {
            // Nothing newer is offered where it might not start.
            if (OsSupport.ThisComputer() is not null) return;
            var updater = new Updater(TestFeed);
            if (updater.FetchAsync().GetAwaiter().GetResult() is not null) updater.InstallAfterExit();
            return;
        }
        // Proves the engine this copy carries can play a file, for the release checks.
        if (args is ["--check-engine", var file])
        {
            Environment.Exit(EngineCheck.Run(file, Console.Error));
        }
        // Adds the app to Windows' "Open with" list, or takes it out, and does nothing else.
        if (args is ["--register-open-with" or "--unregister-open-with"])
        {
            Offer(args[0] == "--register-open-with");
            return;
        }
        Announce();
        // One player: a second copy passes its files to the first and closes. Where the first
        // does not answer, this one opens them itself.
        var folder = SessionStore.DefaultFolder();
        if (!SingleInstance.Claim(folder, out var mine) && SingleInstance.HandOver(folder, args, TimeSpan.FromSeconds(5))) return;
        Running = mine;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>This copy's hold on being the one player; null where it has none.</summary>
    public static SingleInstance? Running { get; private set; }

    // Tells the other Recon apps where this one is. Written at each start, so it follows a move.
    private static void Announce()
    {
        var launch = InstalledFile.Launch(Environment.ProcessPath,
            Environment.GetEnvironmentVariable("APPIMAGE"), Environment.GetEnvironmentVariable("APPDIR"));
        if (launch is null) return;
        var version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        // Without the commit that follows a "+".
        InstalledFile.Write(InstalledFile.AppLinkFolder(), launch, version?.Split('+')[0] ?? "");
        // An AppImage adds itself to nothing, so the menu entry is written here.
        if (OperatingSystem.IsLinux() && launch == Environment.GetEnvironmentVariable("APPIMAGE"))
            DesktopEntry.Write(DesktopEntry.DataHome(), launch, Icon());
    }

    private static byte[] Icon()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("icon.png")!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    // In or out of Windows' "Open with" list.
    private static void Offer(bool add)
    {
        if (OperatingSystem.IsWindows()) OpenWith.Apply(add, Environment.ProcessPath!);
    }

    /// <summary>For proving updates work: a folder of test builds to update from.</summary>
    public static string? TestFeed => Environment.GetEnvironmentVariable("RMP_UPDATE_FEED");

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
