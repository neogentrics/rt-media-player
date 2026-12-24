namespace ReconMediaPlayer.Core.Sound;

/// <summary>A preamp and ten bands, each in decibels above or below leaving the sound alone.</summary>
public sealed class EqualiserChoice
{
    public const int BandCount = 10;
    public const float MinBand = -20, MaxBand = 20;
    // The engine's preamp stops at 20 and leaves the sound alone at 12.
    public const float MinPreamp = -20, MaxPreamp = 8;

    public float Preamp { get; set; }
    public float[] Bands { get; set; } = new float[BandCount];

    public EqualiserChoice Copy() => new() { Preamp = Preamp, Bands = [.. Bands] };

    /// <summary>Puts whatever was read from a file back inside its limits.</summary>
    public static EqualiserChoice Sound(EqualiserChoice? read)
    {
        var choice = new EqualiserChoice();
        if (read is null) return choice;
        choice.Preamp = Within(read.Preamp, MinPreamp, MaxPreamp);
        for (var i = 0; i < BandCount && i < (read.Bands?.Length ?? 0); i++)
            choice.Bands[i] = Within(read.Bands![i], MinBand, MaxBand);
        return choice;
    }

    private static float Within(float value, float low, float high) =>
        float.IsFinite(value) ? Math.Clamp(value, low, high) : 0;
}

/// <summary>A ready-made setting, by the name the engine gives it.</summary>
public sealed record EqualiserPreset(string Name, EqualiserChoice Choice);
