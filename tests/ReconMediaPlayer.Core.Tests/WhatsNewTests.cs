using ReconMediaPlayer.Core.Help;

namespace ReconMediaPlayer.Core.Tests;

public sealed class WhatsNewTests
{
    private const string Log = """
        # Changelog

        ## [Unreleased]
        - Not out yet.

        ## [1.3.0] - 2027-01-10

        ### In short
        - **A headline.** One plain
          sentence.
        - Without a headline.

        ### Added
        - The full notes, with a [link](https://example.com) and `code`.

        ## [1.2.0]

        An opening line that
        wraps.

        ## [1.1.0]
        - Old.

        ## [1.0.0]
        - Older.

        ## [0.1.0-alpha.2]
        - A test build.

        [1.3.0]: https://example.com
        """;

    [Fact]
    public void AVersionIsReadWithItsShortListApart()
    {
        var entry = Assert.Single(WhatsNew.Since(Log, "1.2.0", "1.3.0"));

        Assert.Equal("1.3.0", entry.Version);
        Assert.Equal([new NotePoint("A headline.", "One plain sentence."), new NotePoint("", "Without a headline.")], entry.Points);
        Assert.Equal(["h4", "ul"], entry.Blocks.Select(b => b.Type));
        Assert.Equal("The full notes, with a link and code.", string.Concat(entry.Blocks[1].Items[0].Select(p => p.Words)));
    }

    [Theory]
    [InlineData("1.0.0", "1.3.0", "1.3.0,1.2.0,1.1.0")]
    [InlineData("0.1.0-alpha.2", "1.3.0", "1.3.0,1.2.0,1.1.0,1.0.0")]   // at most four
    [InlineData("", "1.2.0", "1.2.0")]                                  // not known: this one only
    public void TheVersionsSinceTheOneLastSeen(string seen, string current, string expected)
    {
        var due = WhatsNew.Due(Log, current, seen, fresh: false);

        Assert.Equal(expected.Split(','), due.Entries!.Select(e => e.Version));
        Assert.Equal(current, due.Remember);
    }

    [Theory]
    [InlineData("1.3.0", "", true, "1.3.0")]     // a first run: nothing shown, remembered
    [InlineData("1.3.0", "1.3.0", false, null)]  // seen already
    [InlineData("1.2.0", "1.3.0", false, null)]  // gone back: nothing shown or forgotten
    [InlineData("", "1.0.0", false, null)]       // a build with no version
    public void NothingIsShownWhenNothingIsNew(string current, string seen, bool fresh, string? remembered)
    {
        var due = WhatsNew.Due(Log, current, seen, fresh);

        Assert.Null(due.Entries);
        Assert.Equal(remembered, due.Remember);
    }

    [Fact]
    public void AskingShowsThisVersionAndChangesNothing()
    {
        var due = WhatsNew.Due(Log, "1.2.0", "1.2.0", fresh: false, onStart: false);

        Assert.Equal("An opening line that wraps.", Assert.Single(due.Entries!).Lead);
        Assert.Null(due.Remember);
    }

    [Fact]
    public void ATestBuildIsBeforeItsRelease()
    {
        Assert.True(WhatsNew.Older("1.0.0-beta.2", "1.0.0-beta.10"));
        Assert.True(WhatsNew.Older("1.0.0-beta.10", "1.0.0"));
        Assert.False(WhatsNew.Older("1.10.0", "1.9.0"));
    }
}
