using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.Core.Tests;

public class SharedButtonTests
{
    [Fact]
    public void EveryThemeHasTheSharedColoursAndTheirMarksCanBeRead()
    {
        foreach (var theme in ReconThemes.All)
        foreach (var safe in new[] { false, true })
        {
            var set = SharedButtons.For(theme.Id, safe);
            foreach (var colour in new[] { set.Grey, set.Play, set.Pause, set.Stop })
                Assert.True(Rgba.Contrast(colour.Ink, colour.Fill) >= 4.5, $"{theme.Id} {safe}: {Rgba.Contrast(colour.Ink, colour.Fill)}");
            if (!set.Flat) Assert.True(Depth.Apart(set.Play.Fill, set.Pause.Fill) >= 60, theme.Id);
        }
    }

    [Fact]
    public void PlayIsGreenPauseOrangeAndStopRedUnlessColourSafe()
    {
        var usual = SharedButtons.For("light", colourSafe: false);
        Assert.True(usual.Play.Fill.G > usual.Play.Fill.R && usual.Play.Fill.G > usual.Play.Fill.B);
        Assert.True(usual.Pause.Fill.R > usual.Pause.Fill.G && usual.Pause.Fill.G > usual.Pause.Fill.B);
        Assert.True(usual.Stop.Fill.R > usual.Stop.Fill.G + 80);
        var safe = SharedButtons.For("light", colourSafe: true);
        Assert.True(safe.Play.Fill.B > safe.Play.Fill.R);
        Assert.NotEqual(usual.Stop.Fill, safe.Stop.Fill);
    }
}
