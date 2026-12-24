using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Tests;

public sealed class TranscriptTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void ReadsSrtAndGivesTheLineForTheMoment()
    {
        var words = Transcript.Parse("1\r\n00:00:01,000 --> 00:00:02,500\r\n<i>Hello</i> &amp; welcome\r\nsecond line\r\n\r\n2\r\n01:00:00,000 --> 01:00:01,000\r\n{\\an8}Later\r\n")!;

        Assert.Equal("", words.LineAt(S(0.5)));
        Assert.Equal("Hello & welcome\nsecond line", words.LineAt(S(1)));
        Assert.Equal("", words.LineAt(S(2.5)));
        Assert.Equal("Later", words.LineAt(S(3600.2)));
    }

    [Fact]
    public void ReadsWebVttWithoutHoursAndLeavesNotesOut()
    {
        var words = Transcript.Parse("WEBVTT\n\nNOTE made by hand\n\nintro\n00:01.000 --> 00:02.000 align:center\n<v Narrator>Once upon a time\n")!;

        Assert.Equal("Once upon a time", Assert.Single(words.Cues).Text);
        Assert.Equal("Once upon a time", words.LineAt(S(1.5)));
    }

    [Fact]
    public void NothingToShowIsNoTranscript()
    {
        Assert.Null(Transcript.Parse("just some notes\n"));
        Assert.Null(Transcript.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".srt")));
    }
}
