using ReconMediaPlayer.Core.Help;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.Core.Tests;

public sealed class HelpTests
{
    private static string RepoHelp()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "ReconMediaPlayer.sln"))) folder = folder.Parent;
        return Path.Combine(folder!.FullName, "help");
    }

    [Fact]
    public void MarkdownBecomesBlocks()
    {
        var blocks = HelpMarkdown.Parse("# Title\n\nSome **bold**\nover two lines.\n\n## Part\n\n- one `code`\n- two\n[[button: Go | settings]]\n<!-- hidden -->\n");

        Assert.Equal(
            [
                new HelpBlock(HelpKind.Title, "Title"),
                new HelpBlock(HelpKind.Paragraph, "Some bold over two lines."),
                new HelpBlock(HelpKind.Heading, "Part"),
                new HelpBlock(HelpKind.Bullet, "one code"),
                new HelpBlock(HelpKind.Bullet, "two"),
                new HelpBlock(HelpKind.Button, "Go", "settings")
            ],
            blocks);
    }

    [Fact]
    public void EveryGuideIsReadableAndItsButtonsDoSomething()
    {
        var guides = HelpGuides.Load(RepoHelp());

        Assert.Equal("00-home", guides[0].Id); // the home page first
        Assert.True(guides.Count >= 9);
        Assert.Equal(guides.Select(g => g.Id).Order(StringComparer.Ordinal), guides.Select(g => g.Id));
        foreach (var guide in guides)
        {
            Assert.Contains(guide.Blocks, b => b.Kind == HelpKind.Title);
            Assert.True(guide.Text.Length > 80, guide.Id);
            foreach (var button in guide.Blocks.Where(b => b.Kind == HelpKind.Button))
                Assert.Contains(button.Action, HelpMarkdown.Actions);
        }
        // The old name stays only where the history is told.
        Assert.DoesNotContain(guides.Where(g => g.Id != "99-faq"), g => g.Text.Contains("Recon Media Player"));
    }

    [Fact]
    public void TheSkinInTheGuideLoads()
    {
        var code = HelpGuides.Load(RepoHelp()).Single(g => g.Id == "14-make-a-skin")
            .Blocks.Where(b => b.Kind == HelpKind.Code).ToList();
        using var file = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(file, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, block) in new[] { ("manifest.json", code[0]), ("layout.json", code[1]) })
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(block.Text);
            }
        }
        file.Position = 0;

        Assert.Equal("Pebble", ReconMediaPlayer.Core.Skins.ReconSkin.Load(file).Name);
    }

    [Fact]
    public void GuidesAreFoundByWordsInAnyPart()
    {
        var guides = HelpGuides.Load(RepoHelp());

        Assert.Contains(guides, g => g.Id == "04-web-address" && g.Matches(["web", "address"]));
        Assert.Contains(guides.Where(g => g.Matches(["subtitles"])), g => g.Id == "03-video");
        Assert.DoesNotContain(guides, g => g.Matches(["zzzqq"]));
    }

    [Fact]
    public void TheTourIsOfferedOnceAndCanBeSkippedResumedAndFinished()
    {
        var settings = new Settings();
        Assert.True(Tutorial.ShouldOffer(settings)); // a first start, or an update from a version with none

        Tutorial.Go(settings, 3);
        Assert.False(Tutorial.ShouldOffer(settings)); // started: not offered again
        Assert.Equal(3, Tutorial.Resume(settings));

        Tutorial.Skip(settings);
        Assert.Equal(3, Tutorial.Resume(settings)); // skipping keeps the place

        Tutorial.Finish(settings);
        Assert.False(Tutorial.ShouldOffer(settings));
        Assert.Equal(0, Tutorial.Resume(settings)); // played again from the start

        Assert.False(Tutorial.ShouldOffer(new Settings { TutorialSkipped = true }));
        Assert.Equal(Tutorial.Steps.Count - 1, Tutorial.Resume(new Settings { TutorialStep = 99 }));
    }

    [Fact]
    public void ThePracticeSoundIsAShortValidWave()
    {
        var folder = Directory.CreateTempSubdirectory("rmp-test-").FullName;
        try
        {
            var path = PracticeSound.Write(folder);
            var bytes = File.ReadAllBytes(path);

            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.Equal(44 + 22050 * 2 * 20, bytes.Length);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void LinesInAFenceAreKeptAsWritten()
    {
        var blocks = HelpMarkdown.Parse("Before\n```\n{ \"a\":\n\n  \"`b`\" }\n```\nAfter");

        Assert.Equal(
            [
                new HelpBlock(HelpKind.Paragraph, "Before"),
                new HelpBlock(HelpKind.Code, "{ \"a\":\n\n  \"`b`\" }"),
                new HelpBlock(HelpKind.Paragraph, "After")
            ], blocks);
    }
}
