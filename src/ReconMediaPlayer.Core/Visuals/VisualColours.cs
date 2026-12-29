using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.Core.Visuals;

/// <summary>The visualiser's own colours, in the order they run across it. All bright, for the dark screen.</summary>
public static class VisualColours
{
    public static IReadOnlyList<Rgba> Several { get; } =
    [
        new(183, 148, 255), new(79, 168, 255), new(47, 211, 192), new(143, 219, 90),
        new(255, 196, 77), new(255, 122, 89), new(255, 111, 181)
    ];

    /// <summary>
    /// How strong the drawing is when words lie over it. Faint enough that the title stays at 4.5:1
    /// over the brightest of the colours, in every theme.
    /// </summary>
    public const double BehindWords = 0.35;

    /// <summary>The colour at a place across the drawing, 0 to 1, blended from the two either side.</summary>
    public static Rgba At(double place)
    {
        var at = Math.Clamp(place, 0, 1) * (Several.Count - 1);
        var low = Math.Min((int)at, Several.Count - 2);
        var (a, b, far) = (Several[low], Several[low + 1], at - low);
        byte Mix(byte from, byte to) => (byte)Math.Round(from + (to - from) * far);
        return new Rgba(Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B));
    }
}
