using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.Core.Tests;

public class ThemeTests
{
    [Fact]
    public void TheCopiedThemeFilesAreAsTheLockSays()
    {
        using var theLock = JsonDocument.Parse(ReconThemes.Text("theme.lock"));
        var files = theLock.RootElement.GetProperty("files").EnumerateObject().ToList();

        Assert.Equal(["theme.css", "themes.json", "crystal.json", "crystal-colors.json", "fonts.json"], files.Select(f => f.Name));
        foreach (var file in files)
        {
            var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(ReconThemes.Text(file.Name))));
            Assert.Equal(file.Value.GetString(), hash);
        }
    }

    /// <summary>The typeface files are copies too: the lock names each one, and they are the files embedded in the app.</summary>
    [Fact]
    public void TheCopiedTypefaceFilesAreAsTheLockSays()
    {
        using var theLock = JsonDocument.Parse(ReconThemes.Text("theme.lock"));
        var fonts = theLock.RootElement.GetProperty("fonts").EnumerateObject().ToList();
        Assert.True(fonts.Count >= 12);

        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Directory.Build.props"))) root = Path.GetDirectoryName(root)!;
        var assets = Path.Combine(root, "src", "ReconMediaPlayer.App", "Assets", "fonts");
        foreach (var file in fonts)
            Assert.Equal(file.Value.GetString(), Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(assets, file.Name)))));
        // Nothing else is shipped from there, and every family has its licence beside its files.
        Assert.Equal(fonts.Count, Directory.GetFiles(assets, "*", SearchOption.AllDirectories).Length);
        foreach (var family in Typefaces.All.Where(t => !t.IsDefault))
        {
            Assert.Contains(fonts, f => f.Name == $"{family.Folder}/LICENSE.txt");
            Assert.Equal(2, fonts.Count(f => f.Name.StartsWith(family.Folder + "/") && !f.Name.EndsWith(".txt")));
        }
    }

    [Fact]
    public void TheTypefacesAreTheSharedFamiliesAfterTheDefault()
    {
        Assert.Equal("default", Typefaces.All[0].Id);
        Assert.True(Typefaces.All[0].IsDefault);
        Assert.Equal(
            ["atkinson-hyperlegible-next", "lexend", "opendyslexic", "inter", "literata", "jetbrains-mono"],
            Typefaces.All.Skip(1).Select(t => t.Id));
        Assert.Equal("JetBrains Mono", Typefaces.Find("jetbrains-mono").Family);
        Assert.Same(Typefaces.Default, Typefaces.Find("no such typeface"));
        Assert.Same(Typefaces.Default, Typefaces.Find(null));
    }

    [Fact]
    public void EveryListedThemeIsRead()
    {
        Assert.Equal(26, ReconThemes.All.Count);
        var paper = ReconThemes.Find("light")!;
        Assert.Equal("Paper", paper.Label);
        Assert.Equal(new Rgba(255, 255, 255), paper.Page.Colour("page"));
        Assert.Equal(new Rgba(0x2f, 0x4a, 0xc0), paper.Panel.Colour("accent")); // the bars have their own
        Assert.Equal("blue-orange", ReconThemes.Find("blueOrange")!.Id); // an older name
        Assert.Null(ReconThemes.Find("auto"));
    }

    /// <summary>
    /// The text the window shows, over every part of every surface it can sit on, in every
    /// theme and look. WCAG AA for normal text is 4.5.
    /// </summary>
    [Fact]
    public void TextCanBeReadInEveryThemeAndLook()
    {
        var failures = new List<string>();
        foreach (var theme in ReconThemes.All)
        foreach (var look in Enum.GetValues<Look>())
        {
            var skin = Skin.For(theme, look);
            var desks = Colours(skin.Desk ?? Fill.Solid(skin.Page));

            Check("stage", skin.Text, [skin.Page]);
            Check("stage soft", skin.SoftText, [skin.Page]);
            Check("chosen row", skin.Text, [skin.Selection.Over(skin.Page)]);
            Check("switched on", skin.BarOnAccent, [skin.BarAccent]);
            Check("main button", skin.OnAccent, [skin.Accent]);
            foreach (var (name, surface) in new[] { ("bar", skin.Bar), ("side", skin.Side) })
            {
                // Words sit away from the very edges, where the finish is strongest.
                var behind = (
                    from desk in desks
                    from own in Colours(surface.Base)
                    from at in new[] { .25, .4, .5, .6, .75 }
                    let painted = own.Over(desk)
                    select surface.Sheen?.At(at).Over(painted) ?? painted).ToList();
                Check(name, skin.BarText, behind);
                Check(name + " button", skin.ButtonText,
                    behind.SelectMany(b => new[] { .3, .5, .7 }.Select(at => skin.Button.At(at).Over(b))).ToList());
                Check(name + " chosen row", skin.BarText, behind.Select(b => skin.BarSelection.Over(b)).ToList());
                Check(name + " hovered row", skin.BarText, behind.Select(b => skin.BarRowHover.Over(b)).ToList());
            }

            void Check(string part, Rgba text, IReadOnlyList<Rgba> backgrounds)
            {
                var worst = backgrounds.Min(b => Rgba.Contrast(text.Over(b), b));
                if (worst < 4.5) failures.Add($"{theme.Id} {look} {part}: {worst:F2}");
            }
        }
        Assert.True(failures.Count == 0, $"{failures.Count} too faint:\n" + string.Join("\n", failures));
    }

    /// <summary>
    /// recon-theme v0.5.0: a button differs from the bar behind it by at least 3:1, in every
    /// theme and look, Solid included. A flat theme (High Contrast) keeps its own buttons.
    /// </summary>
    [Fact]
    public void ButtonsStandApartFromTheirBar()
    {
        var failures = new List<string>();
        foreach (var theme in ReconThemes.All.Where(t => !t.Flat))
        foreach (var look in Enum.GetValues<Look>())
        {
            var skin = Skin.For(theme, look);
            var depth = Depth.For(theme, skin, look);
            var desks = Colours(skin.Desk ?? Fill.Solid(skin.Page)).Select(c => c.Over(skin.Page)).ToList();
            foreach (var (name, bar) in new[] { ("top bar", depth.Menu), ("bottom bar", depth.Bar), ("playlist", depth.Side) })
            {
                var behind = (from desk in desks from at in new[] { .2, .35, .5, .65, .8 } select bar.At(at).Over(desk)).ToList();
                var apart = new[] { .3, .5, .7 }.Min(at => behind.Min(b => Rgba.Contrast(skin.Button.At(at).Over(b), b)));
                if (apart < 3) failures.Add($"{theme.Id} {look} {name}: {apart:F2}");
            }
        }
        Assert.True(failures.Count == 0, $"{failures.Count} too close:\n" + string.Join("\n", failures));
    }

    [Fact]
    public void CrystalIsTakenFromTheNumbersInTheTheme()
    {
        var theme = ReconThemes.Find("dark")!;
        var set = Crystal.For(theme, dark: true)!;
        var skin = Skin.For(theme, Look.Crystal);
        var depth = Depth.For(theme, skin, Look.Crystal);

        Assert.Equal(new Rgba(3, 17, 63, 0xc2 / 255.0), set.Bars.Tint);
        Assert.Equal(7, set.Button.Rim.Count);
        Assert.NotNull(depth.Finish);
        Assert.Null(Depth.For(theme, Skin.For(theme, Look.Solid), Look.Solid).Finish);
        // Facets lie across at 112 degrees, and the cut splits a bar across its middle.
        Assert.Equal(112, Crystal.Facets(set.Bars).Angle);
        Assert.Equal(set.Bars.CutShade, Crystal.Cut(set.Bars).Stops[2].Colour);
        // High Contrast gets none of it.
        Assert.Null(Crystal.For(ReconThemes.Find("contrast")!, dark: true));
    }

    [Fact]
    public void SapphireIsBlueOverEveryThemeWithOrangeButtons()
    {
        foreach (var name in new[] { "dark", "light", "evergreen", "scarlet" })
        {
            var theme = ReconThemes.Find(name)!;
            var sapphire = Skin.For(theme, Look.Sapphire);
            var crystal = Skin.For(theme, Look.Crystal);

            Assert.NotNull(sapphire.Colours!.Selected);
            Assert.Equal(sapphire.Colours.Button.Fill, Crystal.For(ReconThemes.Find("blue")!, theme.Panel.Dark, sapphire: true)!.Button.Fill);
            Assert.True(sapphire.Colours.Button.Fill.R > sapphire.Colours.Button.Fill.B); // orange, not blue
            Assert.NotEqual(crystal.Bar, sapphire.Bar);
            Assert.Equal(Rgba.White, Depth.For(theme, sapphire, Look.Sapphire).PickedText); // white words on its blue
        }
        Assert.Null(Crystal.For(ReconThemes.Find("contrast")!, dark: true, sapphire: true));
    }

    [Fact]
    public void ThePlayButtonKeepsItsIconReadable()
    {
        var failures = new List<string>();
        foreach (var theme in ReconThemes.All.Where(t => !t.Flat))
        foreach (var dark in new[] { true, false })
        {
            var (centre, ink, rim) = Crystal.Play(theme.Panel.Colour("accent"), dark);
            if (Rgba.Contrast(ink, centre) < 4.5) failures.Add($"{theme.Id} dark={dark}: {Rgba.Contrast(ink, centre):F2}");
            Assert.Equal(9, rim.Count);
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    /// <summary>The finish on top of the theme must not make anything harder to see.</summary>
    [Fact]
    public void TheDepthKeepsWordsAndMarksVisible()
    {
        var failures = new List<string>();
        foreach (var theme in ReconThemes.All)
        foreach (var look in Enum.GetValues<Look>())
        {
            var skin = Skin.For(theme, look);
            var depth = Depth.For(theme, skin, look);
            var desks = Colours(skin.Desk ?? Fill.Solid(skin.Page)).Select(c => c.Over(skin.Page)).ToList();
            double[] inABar = [.2, .35, .49, .5, .65, .8];

            Check("bar", 4.5, skin.BarText, On(depth.Bar, inABar));
            Check("menu", 4.5, skin.BarText, On(depth.Menu, inABar));
            Check("playlist", 4.5, skin.BarText, On(depth.Side, [0, .2, .4, .6, .8, 1]));
            Check("button mark", 3, depth.Mark, On(depth.Plate, [.25, .45, .52, .75]));
            Check("picked row", 4.5, depth.PickedText, On(depth.Picked, [.2, .35, .5, .65, .8]));
            Check("orb mark", 3, depth.OrbMark, [depth.OrbMiddle]);
            Check("screen title", 4.5, depth.ScreenText, [depth.ScreenCentre, depth.ScreenMiddle, depth.ScreenEdge]);
            Check("screen details", 4.5, depth.ScreenSoft, [depth.ScreenCentre, depth.ScreenMiddle, depth.ScreenEdge]);
            Check("screen accent", 4.5, depth.ScreenAccent, [depth.ScreenCentre, depth.ScreenMiddle, depth.ScreenEdge]);

            IReadOnlyList<Rgba> On(Fill fill, double[] at) =>
                (from desk in desks from place in at select fill.At(place).Over(desk)).ToList();

            void Check(string part, double least, Rgba front, IReadOnlyList<Rgba> backgrounds)
            {
                var worst = backgrounds.Min(b => Rgba.Contrast(front.Over(b), b));
                if (worst < least) failures.Add($"{theme.Id} {look} {part}: {worst:F2}");
            }
        }
        Assert.True(failures.Count == 0, $"{failures.Count} too faint:\n" + string.Join("\n", failures));
    }

    [Fact]
    public void TheLooksAreNamedAsInEveryReconApp()
    {
        Assert.Equal(
            ["Solid", "Metallic", "Glass", "Crystal", "Sapphire", "Neon Glow", "Matte", "Retro CRT", "Holographic", "Carbon"],
            Enum.GetValues<Look>().Select(look => look.Label()));
    }

    /// <summary>A pattern or a wash lies on top of the bar's fill, so words are checked on each of its colours too.</summary>
    [Fact]
    public void WordsCanBeReadOnEveryColourOfTheNewLooks()
    {
        var failures = new List<string>();
        foreach (var theme in ReconThemes.All.Where(t => !t.Flat))
        foreach (var look in Enum.GetValues<Look>().Where(Finishes.Has))
        {
            var skin = Skin.For(theme, look);
            var depth = Depth.For(theme, skin, look);
            Assert.NotNull(depth.Layer);
            foreach (var (name, fill, layer) in new[] { ("bar", depth.Bar, depth.Layer!), ("playlist", depth.Side, depth.SideLayer!) })
            foreach (var over in layer.Over())
            {
                var on = over.Over(fill.At(.5).Over(skin.Page));
                var contrast = Rgba.Contrast(skin.BarText.Over(on), on);
                if (contrast < 4.5) failures.Add($"{theme.Id} {look} {name}: {contrast:F2}");
            }
        }
        Assert.True(failures.Count == 0, $"{failures.Count} too faint:\n" + string.Join("\n", failures));
    }

    [Fact]
    public void HighContrastStaysFlat()
    {
        var theme = ReconThemes.Find("contrast")!;

        Assert.All(Enum.GetValues<Look>(), look => Assert.True(Depth.For(theme, Skin.For(theme, look), look).Flat));
    }

    private static List<Rgba> Colours(Fill fill) =>
        new[] { 0.0, .25, .5, .75, 1.0 }.Select(fill.At).Concat(fill.Stops.Select(s => s.Colour)).Distinct().ToList();

    /// <summary>The orb wears the button face while playing, so that must not look like the face it has paused.</summary>
    [Fact]
    public void PlayingAndPausedLookDifferentInEveryTheme()
    {
        var failures = new List<string>();
        foreach (var theme in ReconThemes.All)
        foreach (var look in Enum.GetValues<Look>())
        {
            var skin = Skin.For(theme, look);
            var depth = Depth.For(theme, skin, look);
            var paused = depth.Finish is null ? depth.OrbMiddle : depth.Finish.PlayCentre;
            var playing = depth.Plate.At(0.5).Over(skin.Page);
            var apart = Math.Abs(paused.R - playing.R) + Math.Abs(paused.G - playing.G) + Math.Abs(paused.B - playing.B);
            if (apart < 60) failures.Add($"{theme.Id} {look}: {apart}");
        }
        Assert.True(failures.Count == 0, $"{failures.Count} look alike:\n" + string.Join("\n", failures));
    }
}
