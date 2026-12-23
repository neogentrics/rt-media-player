using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Suite;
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
            var store = SessionStore.Default();
            // Someone who already uses it here keeps what they have; nobody starts fresh on an
            // unsupported system.
            var unsupported = OsSupport.ThisComputer();
            if (unsupported is not null && !store.Exists)
            {
                Console.Error.WriteLine($"Unsupported system: {unsupported}");
                desktop.MainWindow = new CannotStartWindow(store.Load().Language, unsupported);
                base.OnFrameworkInitializationCompleted();
                return;
            }
            PlayerEngine engine;
            try
            {
                engine = new PlayerEngine();
            }
            // Every released copy carries its engine, so this is a damaged copy, or a developer's
            // build on a Mac or Linux computer without VLC.
            catch (Exception e) when (!OperatingSystem.IsWindows() && CannotStartWindow.IsMissingEngine(e))
            {
                // Also on the error stream, where scripts/test-installer-unix.sh looks for it.
                Console.Error.WriteLine($"Engine not found: {e.Message}");
                desktop.MainWindow = new CannotStartWindow(store.Load().Language, CannotStartWindow.NoEngine, CannotStartWindow.NoEngineAdvice);
                base.OnFrameworkInitializationCompleted();
                return;
            }
            var installed = new Updater(Program.TestFeed);
            var updater = LooseUpdater.Marked(AppContext.BaseDirectory)
                ?? LooseUpdater.ForThisCopy(installed.Version, Environment.GetEnvironmentVariable("APPIMAGE")) ?? (IUpdater)installed;
            if (unsupported is not null) updater = new NoUpdates(updater.Version, Words.T(unsupported));
            var window = new MainWindow(engine, store, restoreQueue: args.Length == 0, updater: updater);
            if (args.Length > 0) window.Opened += (_, _) => window.Model.Open(args);
            desktop.MainWindow = window;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
