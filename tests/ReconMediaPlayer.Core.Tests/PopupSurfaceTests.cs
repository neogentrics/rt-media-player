using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.Core.Tests;

public class PopupSurfaceTests
{
    [Fact]
    public void EveryTexturedLookShowsItInPopupsAndTheirWordsStillRead()
    {
        var failures = new List<string>();
        var faint = new List<string>();
        foreach (var theme in ReconThemes.All)
        foreach (var look in Enum.GetValues<Look>())
        {
            var skin = Skin.For(theme, look);
            var depth = Depth.For(theme, skin, look);
            var surface = PopupSurface.For(theme, skin, depth, look);
            var textured = !theme.Flat && (Finishes.Has(look) || depth.Finish is not null);

            if (textured != surface.Layer is not null) failures.Add($"{theme.Id} {look}: textured {textured}, strength {surface.Strength}");
            if (surface.Layer is not { } layer) continue;
            if (surface.Strength < .25) faint.Add($"{theme.Id} {look}: as weak as {surface.Strength}");
            foreach (var on in PopupSurface.Shown(PopupSurface.Under(skin), layer))
                if (!PopupSurface.Readable(skin, on))
                {
                    failures.Add($"{theme.Id} {look}: hard to read on {on}");
                    break;
                }
        }
        // Strong enough to be seen, not only there.
        failures.AddRange(faint);
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(60)));
    }
}
