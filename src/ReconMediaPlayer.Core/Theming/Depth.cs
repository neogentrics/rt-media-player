namespace ReconMediaPlayer.Core.Theming;

/// <summary>
/// What only Crystal has: the facets of light over the bars and the side panel, the colours of
/// each layer's edges and glow, and the faceted rims of the round buttons and the play button.
/// </summary>
public sealed record CrystalFinish(CrystalSet Colours, Fill BarFacets, Fill SideFacets, IReadOnlyList<Rgba> PlayRim, Rgba PlayCentre);

/// <summary>
/// The finish that gives the player depth: chrome bars with a hard line of light across them, a
/// recessed glass screen, a sunken dock for the transport buttons, raised round buttons and a
/// glossy orb to play with. All of it is worked out from the theme, and each layer is weakened
/// where it would make words or marks hard to see. A theme that asks to be flat (High Contrast)
/// gets plain solid shapes with clear edges.
/// </summary>
public sealed record Depth(
    bool Flat,
    double Grain,
    Fill Bar,
    Fill Menu,
    Fill Side,
    Fill Dock,
    Fill Plate,
    Rgba Rim,
    Rgba Mark,
    Rgba OrbLight,
    Rgba OrbMiddle,
    Rgba OrbDark,
    Rgba OrbMark,
    Rgba Ring,
    Fill Picked,
    Rgba PickedText,
    Rgba ScreenCentre,
    Rgba ScreenMiddle,
    Rgba ScreenEdge,
    Rgba ScreenText,
    Rgba ScreenSoft,
    Rgba ScreenAccent,
    Rgba Groove,
    CrystalFinish? Finish = null,
    LookLayer? Layer = null,
    LookLayer? SideLayer = null)
{
    /// <summary>The ring round a button, where the look's buttons are dark glass.</summary>
    public bool GlassButtons => Layer?.Lit is not null;

    /// <summary>How far out from the orb's light its own colour is reached, from 0 to 1.</summary>
    public const double OrbMiddleAt = 0.5;

    private static readonly Rgba Black = new(0, 0, 0);

    /// <summary>
    /// The play button while playing wears the round buttons' face. Where that is too near its
    /// paused colour (orange buttons under an orange accent), it wears the picked one.
    /// </summary>
    public bool PlayingIsPicked => Apart(Plate.At(0.5), PausedFace) is var plate && plate < 90
        && Apart(Picked.At(0.5), PausedFace) > plate;

    /// <summary>The middle of the play button while paused.</summary>
    public Rgba PausedFace => Finish?.PlayCentre ?? OrbMiddle;

    /// <summary>How far apart two colours look, roughly: from 0 to 765.</summary>
    public static int Apart(Rgba one, Rgba other) =>
        Math.Abs(one.R - other.R) + Math.Abs(one.G - other.G) + Math.Abs(one.B - other.B);

    // Words sit between these heights of a bar; its very top and bottom edges are only light.
    private static readonly double[] WhereWordsSit = [0.2, 0.35, 0.49, 0.5, 0.65, 0.8];

    public static Depth For(Theme theme, Skin skin, Look look)
    {
        var asItIs = theme; // the look's hues come from the theme as it is
        if (theme.Flat) look = Look.Solid;
        theme = Finishes.Dress(theme, look);
        // What shows through a see-through bar.
        var behind = skin.Desk is { } desk
            ? new[] { 0.0, .25, .5, .75, 1 }.Select(desk.At).Concat(desk.Stops.Select(s => s.Colour))
                .Select(c => c.Over(skin.Page)).ToList()
            : [skin.Page];
        // The bar's own colour made solid, over whichever part of the backdrop its words like best.
        Rgba Solidly(Fill own) => behind.Select(b => own.At(0.5).Over(b))
            .MaxBy(c => Rgba.Contrast(skin.BarText.Over(c), c));
        var chrome = Solidly(skin.Bar.Base);
        var side = Solidly(skin.Side.Base);
        var words = skin.BarText.Over(chrome);
        var accent = skin.BarAccent.Over(chrome);
        var flat = theme.Flat;
        var dark = skin.PanelDark;

        var orbMark = Rgba.Contrast(skin.BarOnAccent, accent) >= 3 ? skin.BarOnAccent
            : Rgba.Contrast(Rgba.White, accent) >= Rgba.Contrast(Black, accent) ? Rgba.White
            : Black;

        // A picked row is the accent, deepened (or paled) until its words read on all of it.
        var pickedText = Rgba.Contrast(Rgba.White, accent) >= Rgba.Contrast(Black, accent) ? Rgba.White : Black;
        var picked = accent;
        for (var step = 0; step < 20 && Rgba.Contrast(pickedText, picked) < 5.5; step++)
            picked = (pickedText == Rgba.White ? Black : Rgba.White).WithAlpha(0.08).Over(picked);

        // The screen is dark glass in every theme, tinted by the accent.
        // Its edges are the theme's own panel colour darkened (the accent's, under a pale panel).
        // A look that makes its own bars leaves the screen in the theme's colours.
        var (ground, tint) = (dark ? side : accent, accent);
        if (Finishes.OwnBars(look))
        {
            var themed = Skin.For(asItIs, Look.Solid);
            var flank = themed.Side.Base.At(.5).Over(themed.Page);
            tint = themed.BarAccent.Over(flank);
            ground = themed.PanelDark ? flank : tint;
        }
        var night = Shaded(ground, 0.62);
        var centre = tint.WithAlpha(0.42).Over(Shaded(ground, 0.45));
        var middle = tint.WithAlpha(0.18).Over(Shaded(ground, 0.52));
        var screenText = new Rgba(244, 240, 246);
        var screenSoft = new Rgba(198, 190, 208);
        Rgba Under(Rgba colour)
        {
            for (var step = 0; step < 20 && Rgba.Contrast(screenSoft, colour) < 4.8; step++) colour = Black.WithAlpha(0.12).Over(colour);
            return colour;
        }
        (centre, middle, night) = (Under(centre), Under(middle), Under(night));
        var gold = asItIs.Panel.Colour("accent-2", "accent").Over(night);
        for (var step = 0; step < 20 && new[] { centre, middle, night }.Min(on => Rgba.Contrast(gold, on)) < 4.55; step++) gold = Rgba.White.WithAlpha(0.15).Over(gold);

        if (flat)
        {
            var plain = Fill.Solid(chrome);
            return new Depth(true, 0, plain, plain, Fill.Solid(side), plain, plain, words, words,
                accent, accent, accent, orbMark, words, Fill.Solid(accent), orbMark,
                Black, Black, Black, Rgba.White, Rgba.White, Rgba.White, words.WithAlpha(0.45));
        }

        const double shine = 1.0;
        var glass = look == Look.Glass ? 0.86 : 1.0;

        var bar = Fit(strength => dark
            ? Down((Light(chrome, .38 * shine * strength), 0), (Light(chrome, .17 * shine * strength), .08),
                   (Light(chrome, .08 * strength), .49), (Shaded(chrome, .38 * strength), .5),
                   (Shaded(chrome, .18 * strength), .82), (Light(chrome, .09 * strength), 1))
            : Down((Light(chrome, .95 * strength), 0), (Light(chrome, .70 * strength), .08),
                   (Light(chrome, .35 * strength), .49), (Shaded(chrome, .09 * strength), .5),
                   (Shaded(chrome, .03 * strength), .82), (Light(chrome, .45 * strength), 1)), words, glass, behind);
        var menu = Fit(strength => dark
            ? Down((Light(chrome, .13 * shine * strength), 0), (Shaded(chrome, .12 * strength), 1))
            : Down((Light(chrome, .80 * strength), 0), (Shaded(chrome, .07 * strength), 1)), words, glass, behind);
        var panel = Fit(strength => dark
            ? Down((Light(side, .12 * shine * strength), 0), (Shaded(side, .20 * strength), .4), (Shaded(side, .40 * strength), 1))
            : Down((Light(side, .70 * strength), 0), (side, .4), (Shaded(side, .08 * strength), 1)),
            skin.BarText.Over(side), glass, behind, [0, .2, .4, .6, .8, 1]);
        var dock = dark
            ? Down((Shaded(chrome, .60), 0), (Shaded(chrome, .18), 1))
            : Down((Shaded(chrome, .22), 0), (Shaded(chrome, .05), 1));

        // The button face: lit from above, with the same hard line as the bars. Where the theme
        // gives buttons their own colour (v0.5.0), that is the face and its words the mark.
        var mark = skin.Colours is null ? words : skin.ButtonText;
        var plate = Fill.Solid(chrome);
        if (skin.Colours is not null) plate = skin.Button;
        else foreach (var strength in new[] { 1, 0.75, 0.5, 0.25 })
        {
            var candidate = dark
                ? Down((Light(chrome, .46 * strength), 0), (Light(chrome, .20 * strength), .45),
                       (Shaded(chrome, .12 * strength), .52), (Light(chrome, .10 * strength), 1))
                : Down((Rgba.White, 0), (Light(chrome, .60 * strength), .45),
                       (Shaded(chrome, .12 * strength), .52), (Light(chrome, .35 * strength), 1));
            if (new[] { .25, .45, .52, .75 }.Any(at => Rgba.Contrast(mark, candidate.At(at)) < 3)) continue;
            plate = candidate;
            break;
        }

        CrystalFinish? crystal = null;
        var orbCentre = accent;
        if (look is Look.Crystal or Look.Sapphire && skin.Colours is { } k)
        {
            // Sapphire's chosen row is its own blue, with white words.
            if (k.Selected is { } chosen) (picked, pickedText) = (chosen.Fill, chosen.Ink);
            // Cut and bright. Each layer is made as strong as its words allow, facets included.
            (Fill Made, Fill Facets) Strongest(CrystalLayer layer, Func<Fill> cut, Rgba under, double[] places)
            {
                foreach (var strength in new[] { 1, 0.75, 0.5, 0.25, 0 })
                {
                    var made = Cast(cut(), under, strength);
                    var facets = Weaker(Crystal.Facets(layer), strength);
                    var facetted = facets.Stops.Select(f => f.Colour).Where(c => c.A > 0).Distinct().ToList();
                    if (places.All(at => new[] { made.At(at) }.Concat(facetted.Select(f => f.Over(made.At(at))))
                            .All(on => behind.All(b => Rgba.Contrast(words, on.Over(b)) >= 4.5))))
                        return (made, facets);
                }
                return (Cast(cut(), under, 0), Weaker(Crystal.Facets(layer), 0));
            }

            var (barFill, barFacets) = Strongest(k.Bars, () => Crystal.Cut(k.Bars), chrome, WhereWordsSit);
            var (sideFill, sideFacets) = Strongest(k.Side,
                () => Down((k.Side.CutHigh, 0), (Rgba.Clear, .25), (Rgba.Clear, 1)), side, [0, .2, .4, .6, .8, 1]);
            bar = menu = barFill;
            panel = sideFill;
            var (playCentre, playInk, playRim) = Crystal.Play(accent, dark);
            orbMark = playInk;
            orbCentre = playCentre;
            crystal = new CrystalFinish(k, barFacets, sideFacets, playRim, playCentre);
        }

        LookLayer? barLayer = null, sideLayer = null;
        var rim = Black.WithAlpha(dark ? 0.75 : 0.35);
        if (Finishes.Has(look))
        {
            (Fill, LookLayer) Laid(Rgba under, double[] places, bool sideways)
            {
                var layer = Finishes.For(asItIs, look, dark, sideways);
                if (layer.Base is { } material) return (material, layer);
                foreach (var strength in new[] { 1, 0.75, 0.5, 0.25, 0 })
                {
                    var weak = layer.At(strength);
                    var tinted = weak.Tint.Over(under);
                    var shown = weak.Over().Select(over => over.Over(tinted)).ToList();
                    if (shown.All(on => Rgba.Contrast(words, on) >= 4.5)) return (Fill.Solid(tinted), weak);
                }
                return (Fill.Solid(under), layer.At(0));
            }
            (bar, barLayer) = Laid(chrome, WhereWordsSit, false);
            (panel, sideLayer) = Laid(side, [0, .2, .4, .6, .8, 1], true);
            menu = bar;
            if (barLayer.Lit is { } lit)
            {
                // On is lit up, with dark marks; the play button is lit too.
                (picked, pickedText) = (lit, new Rgba(7, 7, 12));
                orbCentre = lit;
                orbMark = pickedText;
                rim = lit;
            }
        }

        var pickedFill = Down((Light(picked, .14), 0), (picked, .49), (Shaded(picked, .24), .5), (Shaded(picked, .06), 1));
        if (barLayer?.Lit is not null || new[] { .2, .35, .49, .5, .65, .8 }.Any(at => Rgba.Contrast(pickedText, pickedFill.At(at)) < 4.5))
            pickedFill = Fill.Solid(picked);

        // Where neither the raised colour nor the picked one tells playing from paused, a paled or deepened one does.
        var paused = crystal?.PlayCentre ?? orbCentre;
        if (Apart(plate.At(0.5), paused) < 60 && Apart(pickedFill.At(0.5), paused) < 60)
        {
            var toward = Rgba.Contrast(Rgba.White, paused) >= Rgba.Contrast(Black, paused) ? Rgba.White : Black;
            picked = toward.WithAlpha(0.6).Over(paused);
            pickedText = toward == Rgba.White ? Black : Rgba.White;
            pickedFill = Fill.Solid(picked);
        }

        return new Depth(
            false,
            look == Look.Glass || Finishes.Has(look) ? 0 : look == Look.Metallic ? 0.09 : 0.05,
            bar,
            menu,
            panel,
            dock,
            plate,
            rim,
            mark,
            Light(accent, orbMark == Rgba.White ? 0.28 : 0.45),
            orbCentre,
            Shaded(accent, orbMark == Rgba.White ? 0.62 : 0.35),
            orbMark,
            dark ? Light(chrome, .55) : Shaded(chrome, .30),
            pickedFill,
            pickedText,
            centre,
            middle,
            night,
            screenText,
            screenSoft,
            gold,
            dark ? Shaded(chrome, .70) : Shaded(chrome, .28),
            crystal,
            barLayer,
            sideLayer);
    }

    // A fill with each of its colours put over a solid colour, made weaker by a share.
    private static Fill Cast(Fill fill, Rgba under, double strength) =>
        fill with { Stops = fill.Stops.Select(s => s with { Colour = s.Colour.WithAlpha(s.Colour.A * strength).Over(under) }).ToList() };

    private static Fill Weaker(Fill fill, double strength) =>
        fill with { Stops = fill.Stops.Select(s => s with { Colour = s.Colour.WithAlpha(s.Colour.A * strength) }).ToList() };

    private static Rgba Light(Rgba colour, double amount) => Rgba.White.WithAlpha(Math.Clamp(amount, 0, 1)).Over(colour);

    private static Rgba Shaded(Rgba colour, double amount) => Black.WithAlpha(Math.Clamp(amount, 0, 1)).Over(colour);

    private static Fill Down(params (Rgba Colour, double At)[] stops) =>
        new(180, stops.Select(s => new Stop(s.Colour, s.At)).ToList());

    // The strongest version whose words still read, a little see-through for Glass if they still
    // do with what shows through; solid otherwise.
    private static Fill Fit(Func<double, Fill> make, Rgba words, double opacity, IReadOnlyList<Rgba> behind, double[]? places = null)
    {
        foreach (var through in new[] { opacity, 1 })
        foreach (var strength in new[] { 1, 0.75, 0.5, 0.25, 0 })
        {
            var made = make(strength);
            var candidate = made with { Stops = made.Stops.Select(s => s with { Colour = s.Colour.WithAlpha(through) }).ToList() };
            if (behind.All(b => (places ?? WhereWordsSit).All(at => Rgba.Contrast(words, candidate.At(at).Over(b)) >= 4.5)))
                return candidate;
        }
        return make(0);
    }
}
