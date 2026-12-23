namespace ReconMediaPlayer.Core.Theming;

/// <summary>
/// The finishes a person can pick. The picker, the command list and the tests are all made from
/// this list, and the choice is saved by name: a new shared look needs a name added here, its
/// rule in <see cref="Skin.For"/> and its finish in <see cref="Depth.For"/>.
/// </summary>
public enum Look
{
    Solid,
    Metallic,
    Glass,
    Crystal,
    Sapphire,
    Neon,
    Matte,
    Retro,
    Holographic,
    Carbon
}

public static class LookNames
{
    /// <summary>The name a person sees, the same in every Recon app. The saved name is the enum's own.</summary>
    public static string Label(this Look look) => look switch
    {
        Look.Neon => "Neon Glow",
        Look.Retro => "Retro CRT",
        _ => look.ToString()
    };
}

/// <summary>A surface: its own colour or gradient, and the finish painted over it.</summary>
public sealed record Surface(Fill Base, Fill? Sheen);

/// <summary>Every colour the window uses, worked out from a theme and a look.</summary>
public sealed record Skin(
    bool PageDark,
    bool PanelDark,
    Fill? Desk,
    Surface Bar,
    Surface Side,
    Fill Button,
    Rgba ButtonText,
    Rgba ButtonBorder,
    Rgba ButtonHover,
    Rgba BarText,
    Rgba BarAccent,
    Rgba BarOnAccent,
    Rgba BarSelection,
    Rgba BarBorder,
    Rgba Page,
    Rgba Text,
    Rgba SoftText,
    Rgba Accent,
    Rgba OnAccent,
    Rgba Selection,
    Rgba Border,
    CrystalSet? Colours)
{
    /// <summary>
    /// The playlist row under the pointer: half way from the bar to a chosen row, so words that
    /// can be read on both can be read on it.
    /// </summary>
    public Rgba BarRowHover => BarSelection.WithAlpha(BarSelection.A * .5);

    /// <summary>
    /// Solid is the theme as it is. Metallic and Glass follow recon-theme's finishes, with the
    /// same strengths: how strong each layer is comes from the lightness of the text on it.
    /// Crystal takes its colours ready worked out. In every look but a flat theme's, buttons take
    /// recon-theme v0.5.0's colour, from across the colour wheel, so they stand apart from their bar.
    /// </summary>
    public static Skin For(Theme theme, Look look)
    {
        if (theme.Flat) look = Look.Solid;
        var page = theme.Page;
        var panel = theme.Panel;

        var text = panel.Colour("text");
        var chrome = panel.Colour("page");
        var l = panel.Colour("text-soft", "text").Lightness();
        var bar = new Surface(page.Fill("toolbar-fill") ?? Fill.Solid(chrome), null);
        var side = new Surface(page.Fill("sidebar-fill") ?? Fill.Solid(chrome), null);
        Fill? desk = null;
        var button = Fill.Solid(panel.Colour("btn-hover"));
        var border = panel.Colour("rule-strong", "chrome-border");
        var buttonText = text;
        var colours = theme.Flat ? null : Crystal.For(theme, panel.Dark, look == Look.Sapphire);

        Rgba Light(double a, double min, double max) => Rgba.White.WithAlpha(Math.Clamp(a, min, max));
        Rgba Dark(double a, double min, double max) => Rgba.Shade.WithAlpha(Math.Clamp(a, min, max));

        if (look == Look.Metallic)
        {
            var top = Light(1.22 - 1.444 * l, .14, .80);
            var faded = Light(.34 - .4 * l, .04, .22);
            var band = Dark(-.05 + .422 * l, .07, .26);
            var low = Light(.533 - .644 * l, .08, .34);
            bar = bar with { Sheen = Down((top, 0), (faded, .3), (band, .7), (low, 1)) };
            side = side with { Sheen = Down((top, 0), (faded, .1), (Rgba.White.WithAlpha(0), .22), (Rgba.White.WithAlpha(0), .82), (band, 1)) };
            button = Down((Light(1.233 - 1.444 * l, .16, .80), 0), (faded, .5), (Dark(.033 + .222 * l, .10, .20), 1));
            border = Dark(-.06 + .62 * l, .24, .45);
        }
        else if (look == Look.Glass)
        {
            var hi = Light(.74 - .8 * l, .14, .55);
            var lo = Light(.187 - .222 * l, .02, .14);
            var pane = Fill.Solid(chrome.WithAlpha(.62));
            bar = new Surface(pane, Down((hi, 0), (lo, 1)));
            side = new Surface(pane, Down((hi, 0), (lo, .4), (lo, 1)));
            desk = page.Fill("glass-desk") ?? Frosted(page);
            button = Down((hi, 0), (lo, 1));
            border = panel.Colour("chrome-border").WithAlpha(.6);
        }

        else if (look is Look.Crystal or Look.Sapphire && colours is not null)
        {
            // Cut and bright: its layers over the theme's own fill. Nothing is see-through.
            bar = new Surface(Tinted(bar.Base, colours.Bars.Tint), Crystal.Cut(colours.Bars));
            side = new Surface(Tinted(side.Base, colours.Side.Tint),
                Down((colours.Side.CutHigh, 0), (Rgba.Clear, .25), (Rgba.Clear, 1)));
        }

        else if (Finishes.Has(look) && !theme.Flat)
        {
            // Laid over the theme's own fill, as strong as the words on it allow. Nothing is see-through.
            var layer = Finishes.For(theme, look, panel.Dark);
            Surface Laid(Surface surface)
            {
                foreach (var strength in new[] { 1, .75, .5, .25, 0 })
                {
                    var weak = layer.At(strength);
                    var made = new Surface(Tinted(surface.Base, weak.Tint), weak.Wash);
                    var readable = (
                        from own in new[] { 0.0, .25, .5, .75, 1 }
                        from over in weak.Over()
                        select over.Over(made.Base.At(own))).All(on => Rgba.Contrast(text.Over(on), on) >= 4.6);
                    if (readable) return made;
                }
                return surface;
            }
            (bar, side) = (Laid(bar), Laid(side));
        }

        var buttonHover = panel.Colour("btn-hover");
        var finished = false;
        if (colours is not null)
        {
            // The button's own colour, with the finish's shine over the top (on a dark bar) or shade
            // under the bottom (on a light one), as recon-theme's buttons.css puts it.
            var fill = colours.Button.Fill;
            var shine = panel.Dark ? Rgba.White.WithAlpha(.45) : Rgba.Clear;
            var shade = panel.Dark ? Rgba.Clear : Rgba.Black.WithAlpha(.22);
            button = look switch
            {
                Look.Solid => Fill.Solid(fill),
                _ when Finishes.Has(look) => Fill.Solid(fill),
                Look.Crystal or Look.Sapphire => Down((shine.Over(fill), 0), (shine.Over(fill), .49), (shade.Over(fill), .5), (shade.Over(fill), 1)),
                _ => Down((shine.Over(fill), 0), (fill, .45), (shade.Over(fill), 1))
            };
            buttonText = colours.Button.Ink;
            border = fill.Mix(.7, Rgba.White);
            buttonHover = Brighter(fill);
            finished = true;
        }

        return new Skin(
            page.Dark,
            panel.Dark,
            desk,
            bar,
            side,
            finished ? button : Readable(button, text, desk ?? Fill.Solid(page.Colour("page")), bar, side),
            buttonText,
            border,
            buttonHover,
            text,
            panel.Colour("accent"),
            panel.Colour("on-accent"),
            panel.Colour("accent-soft"),
            panel.Colour("chrome-border"),
            page.Colour("page"),
            page.Colour("text"),
            page.Colour("text-soft", "text"),
            page.Colour("accent"),
            page.Colour("on-accent"),
            page.Colour("accent-soft"),
            page.Colour("rule-strong", "chrome-border"),
            colours);
    }

    // A theme's own fill with a layer's tint over it.
    private static Fill Tinted(Fill fill, Rgba tint) =>
        fill with { Stops = fill.Stops.Select(s => s with { Colour = tint.Over(s.Colour) }).ToList() };

    // Hover makes a button a tenth brighter.
    private static Rgba Brighter(Rgba c) =>
        new((byte)Math.Min(255, Math.Round(c.R * 1.1)), (byte)Math.Min(255, Math.Round(c.G * 1.1)), (byte)Math.Min(255, Math.Round(c.B * 1.1)));

    // A button's plate that would make the words on it hard to read is thinned until it doesn't.
    private static Fill Readable(Fill plate, Rgba text, Fill desk, params Surface[] surfaces)
    {
        double[] places = [0, .25, .5, .75, 1];
        var behind = (
            from surface in surfaces
            from under in places
            from own in places
            from at in places[1..^1]
            let painted = surface.Base.At(own).Over(desk.At(under))
            select surface.Sheen?.At(at).Over(painted) ?? painted).Distinct().ToList();

        foreach (var strength in new[] { 1, .75, .5, .25 })
        {
            var thinned = plate with
            {
                Stops = plate.Stops.Select(x => x with { Colour = x.Colour.WithAlpha(x.Colour.A * strength) }).ToList()
            };
            var readable = behind.All(b => new[] { .3, .5, .7 }
                .Select(at => thinned.At(at).Over(b))
                .All(on => Rgba.Contrast(text.Over(on), on) >= 4.5));
            if (readable) return thinned;
        }
        return Fill.Solid(Rgba.Clear);
    }

    private static Fill Down(params (Rgba Colour, double At)[] stops) =>
        new(180, stops.Select(s => new Stop(s.Colour, s.At)).ToList());

    // What Glass is frosted over when a theme gives no plain gradient: its two accents on its desk.
    private static Fill Frosted(Palette page)
    {
        var desk = page.Colour("desk");
        return new Fill(135,
        [
            new Stop(page.Colour("accent").WithAlpha(.55).Over(desk), 0),
            new Stop(desk, .5),
            new Stop(page.Colour("accent-2", "accent").WithAlpha(.5).Over(desk), 1)
        ]);
    }
}
