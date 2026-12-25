namespace ReconMediaPlayer.Core.Theming;

/// <summary>
/// The look's own surface for a pop-up window, laid over the colour it already has: a tint, a wash
/// (Metallic's steel, Holographic's rainbow, Crystal's facets) and the look's texture. All of it is
/// weakened together until the window's words read on every part of it.
/// </summary>
/// <param name="Layer">What is laid over, at the strength chosen. Null: the look has no surface of its own.</param>
public sealed record PopupSurface(LookLayer? Layer, double Strength)
{
    private static readonly double[] Strengths = [1, .85, .7, .55, .45, .35, .25, .15, .08];

    public static PopupSurface For(Theme theme, Skin skin, Depth depth, Look look)
    {
        var whole = Whole(theme, skin, depth, look);
        if (whole is null) return new(null, 0);
        var under = Under(skin);
        foreach (var strength in Strengths)
        {
            var layer = whole.At(strength);
            if (Shown(under, layer).All(on => Readable(skin, on))) return new(layer, strength);
        }
        return new(null, 0);
    }

    /// <summary>The colours the window has before anything is laid over it.</summary>
    public static IReadOnlyList<Rgba> Under(Skin skin) => skin.Desk is { } desk
        ? new[] { 0.0, .25, .5, .75, 1 }.Select(desk.At).Concat(desk.Stops.Select(s => s.Colour))
            .Select(c => c.Over(skin.Page)).Distinct().ToList()
        : [skin.Page];

    /// <summary>Every colour that can be behind a word once the layer is laid over.</summary>
    public static IEnumerable<Rgba> Shown(IEnumerable<Rgba> under, LookLayer layer)
    {
        var wash = layer.Wash is { } w
            ? new[] { 0.0, .25, .5, .75, 1 }.Select(w.At).Concat(w.Stops.Select(s => s.Colour)).Distinct().ToList()
            : [Rgba.Clear];
        foreach (var below in under)
        foreach (var colour in wash)
        {
            var washed = colour.Over(layer.Tint.Over(below));
            yield return washed;
            if (layer.Texture == Texture.None) continue;
            yield return layer.TextureA.Over(washed);
            yield return layer.TextureB.Over(washed);
        }
    }

    public static bool Readable(Skin skin, Rgba on) =>
        Rgba.Contrast(skin.Text.Over(on), on) >= 4.5 && Rgba.Contrast(skin.SoftText.Over(on), on) >= 4.5 &&
        Rgba.Contrast(skin.Accent.Over(on), on) >= Math.Min(3, Rgba.Contrast(skin.Accent, skin.Page));

    private static LookLayer? Whole(Theme theme, Skin skin, Depth depth, Look look)
    {
        if (depth.Flat) return null;
        if (depth.Finish is { } crystal)
        {
            var panel = crystal.Colours.Panels.Tint;
            return new(panel.WithAlpha(panel.A * Crystal.PanelStrength), null, crystal.SideFacets, Texture.None,
                Rgba.Clear, Rgba.Clear, Rgba.Clear, "", "", "");
        }
        if (depth.Layer is null) return null;

        var page = Finishes.For(theme, look, skin.PageDark);
        // Steel and foil are drawn in the bar's own material, thinned so the page still shows.
        var wash = look is Look.Metallic or Look.Holographic && page.Base is { } material
            ? material with { Stops = material.Stops.Select(s => s with { Colour = s.Colour.WithAlpha(skin.PageDark ? .14 : .6) }).ToList() }
            : page.Wash;
        var laid = page with { Tint = page.Tint.WithAlpha(page.Tint.A * .4), Base = null, Wash = wash };
        // Foil's white creases glare on a dark page: unless they are toned down here, keeping the
        // words readable takes the whole surface down with them until none of it can be seen.
        return look == Look.Holographic && skin.PageDark
            ? laid with { Tint = laid.Tint.WithAlpha(laid.Tint.A * .5), TextureA = laid.TextureA.WithAlpha(.16) }
            : laid;
    }
}
