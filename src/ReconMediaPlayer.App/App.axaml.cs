using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ReconMediaPlayer.App.Updates;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Files and folders given on the command line, as "Open with" does.
            var args = desktop.Args ?? [];
            PlayerEngine engine;
            try
            {
                engine = new PlayerEngine();
            }
            // Windows carries its own engine. A Mac or Linux copy without VLC says what to install.
            catch (Exception e) when (!OperatingSystem.IsWindows() && NeedsVlcWindow.IsMissingVlc(e))
            {
                // Also on the error stream, where scripts/test-installer-unix.sh looks for it.
                Console.Error.WriteLine($"VLC not found: {e.Message}");
                desktop.MainWindow = new NeedsVlcWindow(SessionStore.Default().Load().Language);
                base.OnFrameworkInitializationCompleted();
                return;
            }
            var installed = new Updater(Program.TestFeed);
            var window = new MainWindow(engine, SessionStore.Default(), restoreQueue: args.Length == 0,
                updater: LooseUpdater.Marked(AppContext.BaseDirectory)
                    ?? LooseUpdater.ForThisCopy(installed.Version, Environment.GetEnvironmentVariable("APPIMAGE")) ?? (IUpdater)installed);
            if (args.Length > 0) window.Opened += (_, _) => window.Model.Open(args);
            desktop.MainWindow = window;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
