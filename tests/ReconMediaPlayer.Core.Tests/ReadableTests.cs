using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.Core.Tests;

/// <summary>
/// What ThemeTests does not reach: the page's own words, the quieter ones, the accent, and the
/// High Contrast theme held to the stricter 7:1 that its name promises.
/// </summary>
public class ReadableTests
{
    // The player draws its quieter words at this strength (the "soft" and hint text).
    private const double Quiet = 0.8;

    [Fact]
    public void ThePagesOwnWordsCanBeReadInEveryTheme()
    {
        var failures = new List<string>();
        foreach (var theme in ReconThemes.All)
        foreach (var look in Enum.GetValues<Look>())
        {
            var skin = Skin.For(theme, look);
            Check(theme, look, "words on the page", skin.Text, skin.Page, 4.5);
            Check(theme, look, "quiet words on the page", skin.Text.WithAlpha(Quiet).Over(skin.Page), skin.Page, 4.5);
            Check(theme, look, "soft words on the page", skin.SoftText, skin.Page, 4.5);
            Check(theme, look, "words on the accent", skin.OnAccent, skin.Accent, 4.5);
            Check(theme, look, "words on a chosen row", skin.Text, skin.Selection.Over(skin.Page), 4.5);
            Check(theme, look, "the accent beside the page", skin.Accent, skin.Page, 3.0);
        }
        Assert.True(failures.Count == 0, $"{failures.Count} too faint:\n" + string.Join("\n", failures.Take(60)));

        void Check(Theme theme, Look look, string what, Rgba front, Rgba back, double wanted)
        {
            var contrast = Rgba.Contrast(front.Over(back), back);
            if (contrast < wanted) failures.Add($"{theme.Id} {look} {what}: {contrast:F2}");
        }
    }

    /// <summary>The accent (the play bar, a ring) beside the bars it sits on, over every part of them. WCAG's 3:1 for marks.</summary>
    [Fact]
    public void TheAccentCanBeSeenOnTheBars()
    {
        var failures = new List<string>();
        foreach (var theme in ReconThemes.All)
        foreach (var look in Enum.GetValues<Look>())
        {
            var skin = Skin.For(theme, look);
            var desks = Colours(skin.Desk ?? Fill.Solid(skin.Page));
            foreach (var (name, surface) in new[] { ("bar", skin.Bar), ("side", skin.Side) })
            foreach (var desk in desks)
            foreach (var own in Colours(surface.Base))
            foreach (var at in new[] { .25, .4, .5, .6, .75 })
            {
                var painted = own.Over(desk);
                var on = surface.Sheen?.At(at).Over(painted) ?? painted;
                var contrast = Rgba.Contrast(skin.BarAccent.Over(on), on);
                if (contrast < 3) failures.Add($"{theme.Id} {look} {name}: {contrast:F2}");
            }
        }
        Assert.True(failures.Count == 0, $"{failures.Count} too faint:\n" + string.Join("\n", failures.Distinct().Take(60)));
    }

    [Fact]
    public void HighContrastIsHeldToSevenToOne()
    {
        var theme = ReconThemes.Find("contrast")!;
        var skin = Skin.For(theme, Look.Solid);
        var bar = skin.Bar.Base.At(.5).Over(skin.Page);

        Assert.True(Rgba.Contrast(skin.Text, skin.Page) >= 7, "page words");
        Assert.True(Rgba.Contrast(skin.BarText, bar) >= 7, "bar words");
        Assert.True(Rgba.Contrast(skin.OnAccent, skin.Accent) >= 7, "words on the accent");
        Assert.True(Rgba.Contrast(skin.ButtonText, skin.Button.At(.5).Over(bar.Over(skin.Page))) >= 7, "button words");
        Assert.True(Rgba.Contrast(skin.Accent, skin.Page) >= 7, "the accent");
        Assert.True(Rgba.Contrast(skin.Border, skin.Page) >= 3, "a border");
    }

    private static List<Rgba> Colours(Fill fill) =>
        new[] { 0.0, .25, .5, .75, 1.0 }.Select(fill.At).Concat(fill.Stops.Select(s => s.Colour)).Distinct().ToList();
}
