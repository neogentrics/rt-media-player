using Avalonia.VisualTree;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using ReconMediaPlayer.App.Updates;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.App.Tests;

public sealed class LooseUpdateTests
{
    private const string Releases = """
        [{"tag_name":"v0.1.0-alpha.3"},{"tag_name":"v0.1.0-alpha.5"},{"tag_name":"v9.0.0","draft":true},
         {"tag_name":"v1.0.0"},{"tag_name":"nonsense"},{"tag_name":"v1.1.0-alpha.1"}]
        """;

    [Theory]
    [InlineData("0.1.0-alpha.4", "1.1.0-alpha.1")]
    [InlineData("0.9.0", "1.0.0")]
    [InlineData("1.0.0", null)]
    [InlineData("1.1.0-alpha.1", null)]
    public void TheNewestReleaseForThisKindOfBuild(string mine, string? offered) =>
        Assert.Equal(offered, LooseUpdater.Newer(mine, Releases));

    [AvaloniaFact]
    public async Task ACopyThatCannotReplaceItselfOffersTheDownloadPage()
    {
        var updater = new LooseUpdater("0.9.0", () => Task.FromResult(Releases));
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), updater: updater);
        window.Show();

        await window.Model.LookForUpdate(asked: false);

        Assert.True(window.FindControl<Border>("UpdateCard")!.IsVisible);
        Assert.Equal("Version 1.0.0 is out.", window.Model.ReadyText);
        Assert.Equal("Open the download page", window.FindControl<Button>("RestartButton")!.Content);
        window.Close();
    }

    [Fact]
    public void OnlyAnAppImageThatCannotBeReplacedIsUpdatedByHand()
    {
        var folder = Directory.CreateTempSubdirectory("rmp-copy-").FullName;
        var appImage = Path.Combine(folder, "player.AppImage");
        Assert.Null(LooseUpdater.ForThisCopy("1.0.0", null));
        Assert.Null(LooseUpdater.ForThisCopy(null, appImage));
        Assert.Null(LooseUpdater.ForThisCopy("1.0.0", appImage));
        Assert.Empty(Directory.GetFiles(folder));
        // A folder that isn't there can't be written to, whoever runs the test.
        Assert.NotNull(LooseUpdater.ForThisCopy("1.0.0", Path.Combine(folder, "gone", "player.AppImage")));
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void APackagedCopyIsKnownByItsMarker()
    {
        var folder = Directory.CreateTempSubdirectory("rmp-mark-").FullName;
        Assert.Null(LooseUpdater.Marked(folder));
        File.WriteAllText(Path.Combine(folder, LooseUpdater.Marker), "1.4.0\n");
        Assert.Equal("1.4.0", LooseUpdater.Marked(folder)!.Version);
        Directory.Delete(folder, recursive: true);
    }

    [AvaloniaFact]
    public void WithoutItsEngineTheWindowSaysWhatToDo()
    {
        var window = new CannotStartWindow("en", CannotStartWindow.NoEngine, CannotStartWindow.NoEngineAdvice);
        window.Show();
        var text = string.Join("\n", window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
        Assert.Contains(CannotStartWindow.NoEngine, text);
        Assert.Contains("releases", text);
        Assert.True(CannotStartWindow.IsMissingEngine(new TypeInitializationException("x", new DllNotFoundException())));
        Assert.False(CannotStartWindow.IsMissingEngine(new InvalidOperationException()));
        window.Close();
    }

    [Fact]
    public async Task AnUnsupportedSystemKeepsItsVersionAndSaysWhy()
    {
        IUpdater updater = new NoUpdates("1.4.0", "why");
        Assert.Equal("why", updater.Why);
        Assert.Null(await updater.FetchAsync());
    }

    private sealed class PortableCopy : IUpdater
    {
        public string? Version => "0.1.0-alpha.4";
        public bool Portable => true;
        public Task<string?> FetchAsync() => Task.FromResult<string?>(null);
        public void RestartAndInstall() { }
        public void InstallAfterExit() { }
    }

    [AvaloniaFact]
    public void APortableCopySaysSo()
    {
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), updater: new PortableCopy());
        Assert.Equal("Version 0.1.0-alpha.4, portable copy", window.Model.VersionText);
    }
}
