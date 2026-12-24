namespace ReconMediaPlayer.Core.Theming;

/// <summary>A fine pattern laid over a bar, which a fill can't describe.</summary>
public enum Texture { None, Scanlines, Weave, Steel, Felt, Foil }

/// <summary>
/// One of recon-theme's drawn looks on one kind of surface: the bar's own material, or a tint over
/// the theme's fill, then a wash and a texture, with its own edge and shadows.
/// </summary>
/// <param name="Base">The bar's material, in place of the theme's colour. Null: <paramref name="Tint"/> goes over that colour.</param>
/// <param name="Lamp">The light that runs along a bar (Neon Glow, Retro CRT).</param>
/// <param name="Lit">What a button that is on is lit with, in the looks whose buttons are dark glass.</param>
public sealed record LookLayer(
    Rgba Tint, Fill? Base, Fill? Wash, Texture Texture, Rgba TextureA, Rgba TextureB,
    Rgba Edge, string BarShadow, string SideShadow, string ButtonShadow,
    Rgba? Lamp = null, Rgba? Lit = null)
{
    /// <summary>Every colour the layer can put over the bar, clear included.</summary>
    public IReadOnlyList<Rgba> Over() =>
        new[] { Rgba.Clear, TextureA, TextureB }
            .Concat(Wash is { } w ? new[] { 0.0, .25, .5, .75, 1 }.Select(w.At).Concat(w.Stops.Select(s => s.Colour)) : [])
            .Distinct().ToList();

    /// <summary>The same layer at a share of its strength. The edge stays.</summary>
    public LookLayer At(double strength) => this with
    {
        Tint = Tint.WithAlpha(Tint.A * strength),
        TextureA = TextureA.WithAlpha(TextureA.A * strength),
        TextureB = TextureB.WithAlpha(TextureB.A * strength),
        Wash = Wash is { } w ? w with { Stops = w.Stops.Select(s => s with { Colour = s.Colour.WithAlpha(s.Colour.A * strength) }).ToList() } : null
    };
}

/// <summary>How round a look's corners are: its bars, its buttons and its pop-ups.</summary>
public sealed record Corners(double Bar, double Button, double Box);

/// <summary>
/// Metallic, Neon Glow, Matte, Retro CRT, Holographic and Carbon as recon-theme v0.12.0 draws them.
/// It has them as CSS only, so they are ported here by hand: every lightness, chroma, hue turn and
/// alpha below is the one in the file of the same name (theme/metallic.css and the rest, and
/// shape.css for the corners). Change them there first.
/// </summary>
public static class Finishes
{
    public static bool Has(Look look) => look is Look.Metallic or Look.Neon or Look.Matte or Look.Retro or Look.Holographic or Look.Carbon;

    /// <summary>Steel and foil are always pale, and tubes, the old monitor and the weave always dark: those bars have words of their own.</summary>
    public static bool OwnBars(Look look) => look is Look.Metallic or Look.Neon or Look.Retro or Look.Holographic or Look.Carbon;

    /// <summary>The looks whose buttons are dark glass with a ring of light round it.</summary>
    public static bool GlassButtons(Look look) => look is Look.Neon or Look.Retro;

    /// <summary>shape.css: no size or place changes, only corners. High Contrast keeps square ones.</summary>
    public static Corners Shape(Look look, bool flat) => flat
        ? new Corners(0, 0, 0)
        : look switch
        {
            Look.Crystal or Look.Sapphire => new Corners(11, 8, 16),
            Look.Matte => new Corners(20, 99, 24),
            Look.Neon => new Corners(12, 99, 14),
            Look.Retro => new Corners(5, 2, 6),
            _ => new Corners(12, 9, 14)
        };

    // The hue a look starts from (--k-base): the theme's accent, or its desk for Matte and Carbon.
    private static Rgba Basis(Theme theme, Look look) =>
        theme.Page.Colour(look is Look.Matte or Look.Carbon && theme.Id != "cyber" ? "desk" : "accent", "accent");

    private static double LampHue(Theme theme, bool second) =>
        theme.Page.Colour(second ? "accent-2" : "accent", "accent").Hue();

    /// <summary>The light a dark glass button is lit with when it is on or held down.</summary>
    public static Rgba Lit(Theme theme, Look look)
    {
        var hue = Basis(theme, look).Hue();
        return look == Look.Retro
            ? Rgba.FromOklch(.87, .13, hue)
            : Rgba.FromOklch(.7, .24, hue).Mix(.45, Rgba.White);
    }

    /// <summary>A dark glass button under the pointer.</summary>
    public static Rgba LitHover(Theme theme, Look look) =>
        Rgba.FromOklch(.3, .09, Basis(theme, look).Hue());

    /// <summary>The theme with the bar colours the look gives it; unchanged for a look that keeps the theme's.</summary>
    public static Theme Dress(Theme theme, Look look)
    {
        if (theme.Flat || !OwnBars(look)) return theme;
        var h = Basis(theme, look).Hue();
        static string Hex(Rgba colour) => $"#{colour.R:x2}{colour.G:x2}{colour.B:x2}";
        string Of(double lightness, double chroma) => Hex(Rgba.FromOklch(lightness, chroma, h));

        var dark = look is Look.Neon or Look.Retro or Look.Carbon;
        // page, chrome-border, text, text-soft, muted, accent, on-accent, accent-soft, rule-strong
        var (page, border, text, soft, muted, accent, onAccent, chosen, rule) = look switch
        {
            Look.Metallic or Look.Holographic => (Of(.975, .006), Of(.67, .03), Of(.19, .012), Of(.22, .012), Of(.25, .014),
                Of(.29, .11), "#ffffff", Of(.88, .06), Of(.42, .03)),
            Look.Neon => (Of(.16, .03), Of(.52, .08), "#ffffff", Of(.94, .015), Of(.88, .025),
                Of(.86, .11), Of(.18, .03), Of(.3, .06), Of(.52, .06)),
            Look.Retro => (Of(.14, .02), Of(.47, .1), Of(.93, .12), Of(.91, .12), Of(.88, .11),
                Of(.92, .13), "#050805", Of(.28, .07), Of(.52, .06)),
            _ => (Of(.2, .006), Of(.52, .08), "#ffffff", Of(.94, .015), Of(.88, .025),
                Of(.86, .11), Of(.18, .03), Of(.32, .05), Of(.52, .06))
        };
        return theme with
        {
            Panel = theme.Panel.With(
                ("color-scheme", dark ? "dark" : "light"), ("page", page), ("chrome", page), ("chrome-border", border),
                ("text", text), ("text-soft", soft), ("muted", muted), ("accent", accent), ("on-accent", onAccent),
                ("accent-soft", chosen), ("rule-strong", rule), ("btn-hover", dark ? "rgba(255,255,255,0.12)" : "rgba(0,0,0,0.12)"))
        };
    }

    /// <param name="dark">The surface has light words.</param>
    /// <param name="side">A side bar, which Neon Glow lights in the theme's second colour.</param>
    public static LookLayer For(Theme theme, Look look, bool dark, bool side = false)
    {
        var basis = Basis(theme, look);
        var h = basis.Hue();
        var c = basis.Chroma();
        // light-dark(oklch(from base L C h / a), oklch(from base L C h / a))
        Rgba Of(double l1, double c1, double a1, double l2, double c2, double a2, double turn = 0) =>
            Rgba.FromOklch(dark ? l2 : l1, dark ? c2 : c1, (h + turn + 360) % 360).WithAlpha(dark ? a2 : a1);
        Rgba At(double l, double chroma) => Rgba.FromOklch(l, chroma, h);
        static string Hex(Rgba colour) => $"#{(byte)Math.Round(colour.A * 255):X2}{colour.R:X2}{colour.G:X2}{colour.B:X2}";
        static Rgba W(double a) => Rgba.White.WithAlpha(a);
        static Rgba K(double a) => Rgba.Black.WithAlpha(a);
        static Rgba Raw(string text) => Rgba.TryParse(text, out var colour) ? colour : Rgba.Clear;
        static Fill Across(double angle, params (Rgba Colour, double At)[] stops) =>
            new(angle, stops.Select(s => new Stop(s.Colour, s.At)).ToList());
        static Fill Named(double angle, params (string Colour, double At)[] stops) =>
            new(angle, stops.Select(s => new Stop(Raw(s.Colour), s.At)).ToList());

        switch (look)
        {
            case Look.Metallic:
            {
                // Brushed steel: bright bands across, a little of the theme's colour in it.
                var tint = At(.62, c).WithAlpha(.13);
                var steel = Named(102,
                    ("#a8afb7", 0.0), ("#eef2f5", .13), ("#b4bbc3", .25), ("#abb2ba", .36), ("#fdfeff", .5),
                    ("#b8bfc7", .62), ("#a9b0b8", .74), ("#e9edf1", .87), ("#adb4bc", 1));
                const string edge = "inset 0 2 1 0 #FFFFFFFF, inset 2 0 1 0 #99FFFFFF, inset 0 -3 2 0 #66000000, inset -2 0 1 0 #42000000";
                return new(tint, Tinted(steel, tint), null, Texture.Steel, W(.2), K(.06), At(.67, .03),
                    $"{edge}, 0 5 11 0 #73000000", edge, "inset 0 1 0 0 #CCFFFFFF, inset 0 -2 2 0 #38000000, 0 2 5 0 #66000000");
            }
            case Look.Holographic:
            {
                // Crumpled tin foil with a rainbow in it, and one white glint across.
                var tint = At(.9, .06).WithAlpha(.25);
                var rainbow = Named(112,
                    ("#ffd3ea", 0.0), ("#ffeccb", .13), ("#f5ffd3", .25), ("#ccffe5", .38), ("#c9f5ff", .51),
                    ("#dcdcff", .64), ("#ffd6f8", .77), ("#ffe5cf", .89), ("#f0ffd8", 1));
                var glint = Across(105, (W(0), .3), (W(.8), .42), (W(0), .52));
                const string edge = "inset 0 0 0 1 #FFFFFFFF, inset 0 2 2 0 #FFFFFFFF, inset 0 -3 5 0 #38000000";
                return new(tint, Tinted(rainbow, tint), glint, Texture.Foil, W(.75), K(.14), At(.65, .16).WithAlpha(.65),
                    $"{edge}, 0 4 10 0 #59000000", edge, "0 2 8 0 #66000000, inset 0 1 0 0 #73FFFFFF");
            }
            case Look.Neon:
            {
                // Glass tubes of light round a dark bar; the side bars are lit in the second colour.
                var hue = LampHue(theme, side);
                var lamp = Rgba.FromOklch(side ? .74 : .7, side ? .21 : .24, hue);
                var night = Rgba.FromOklch(.14, .03, hue);
                var glass = lamp.Mix(.26, Rgba.White);
                var bar = $"inset 0 0 0 2 {Hex(glass)}, inset 0 0 0 3 {Hex(lamp)}, inset 0 0 12 1 {Hex(lamp.WithAlpha(.55))}, 0 0 5 0 {Hex(lamp)}, 0 0 18 0 {Hex(lamp.WithAlpha(.6))}";
                return new(Of(.945, .06, .8, .16, .085, .75), Fill.Solid(night),
                    Across(180, (lamp.WithAlpha(.16), 0), (lamp.WithAlpha(0), .9)),
                    Texture.None, Rgba.Clear, Rgba.Clear, Of(.56, .22, 1, .78, .22, 1),
                    bar, bar, $"0 0 9 0 {Hex(lamp.WithAlpha(.7))}, inset 0 0 7 0 {Hex(lamp.WithAlpha(.55))}",
                    lamp, Lit(theme, look));
            }
            case Look.Retro:
            {
                // The dark glass of a tube, scan lines across it and one glowing colour.
                var phosphor = At(.84, .17);
                var glassFill = Across(180, (At(.17, .035), 0), (At(.25, .065), .45), (At(.12, .02), 1));
                var bar = $"inset 0 0 0 2 {Hex(phosphor)}, inset 0 0 18 0 {Hex(phosphor.WithAlpha(.32))}, 0 0 8 0 {Hex(phosphor.WithAlpha(.45))}";
                return new(Of(.95, .03, .6, .13, .035, .6), glassFill, null,
                    Texture.Scanlines, K(.34), Rgba.Clear, Of(.48, .16, 1, .8, .18, 1),
                    bar, bar, $"0 0 9 0 {Hex(phosphor.WithAlpha(.7))}, inset 0 0 7 0 {Hex(phosphor.WithAlpha(.55))}",
                    At(.8, .15), Lit(theme, look));
            }
            case Look.Carbon:
            {
                // A black weave under a shiny clear coat.
                var night = At(.21, .008);
                var coat = Across(180, (W(.2), 0), (W(.05), .4), (W(0), .42), (W(0), 1));
                var bar = $"inset 0 1 0 0 #80FFFFFF, inset 0 0 0 1 #1FFFFFFF, inset 0 -2 0 0 {Hex(At(.7, .14))}, 0 5 12 0 #80000000";
                return new(Of(.91, .004, .85, .17, .004, .85), Fill.Solid(night), coat,
                    Texture.Weave, K(.42), W(.08), Of(.65, .02, 1, .42, .02, 1),
                    bar, bar, "inset 0 1 0 0 #4DFFFFFF, 0 1 3 0 #73000000");
            }
            case Look.Matte:
            {
                // Felt: big soft shapes, no lines, no shine. The theme's words stay.
                var grain = Of(.865, .02, 1, .39, .02, 1);
                const string soft = "0 5 11 0 #33000000";
                return new(Of(.932, .022, .9, .33, .045, .9), null, null,
                    Texture.Felt, grain, Rgba.Clear, Of(.8, .025, 1, .36, .03, 1),
                    soft, soft, "0 2 0 0 #38000000");
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(look));
        }

        static Fill Tinted(Fill fill, Rgba tint) =>
            fill with { Stops = fill.Stops.Select(s => s with { Colour = tint.Over(s.Colour) }).ToList() };
    }
}
