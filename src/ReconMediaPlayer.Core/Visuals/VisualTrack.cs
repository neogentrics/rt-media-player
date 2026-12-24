namespace ReconMediaPlayer.Core.Visuals;

/// <summary>One moment of a file's sound, to draw from.</summary>
/// <param name="Levels">Loudness of each band, 0 to 255 (see <see cref="Spectrum"/>).</param>
/// <param name="Wave">The shape of the sound over about a thirtieth of a second, -127 to 127.</param>
public sealed record VisualFrame(byte[] Levels, sbyte[] Wave)
{
    public const int Points = 128;

    public static VisualFrame Silence { get; } = new(new byte[Spectrum.Bands], new sbyte[Points]);

    /// <summary>A made-up moment, to show what a style looks like when no music is playing.</summary>
    public static VisualFrame Preview(double seconds)
    {
        var levels = new byte[Spectrum.Bands];
        for (var i = 0; i < levels.Length; i++)
        {
            var level = 0.45 + 0.25 * Math.Sin(seconds * 2.3 + i * 0.45) + 0.2 * Math.Sin(seconds * 3.7 - i * 0.21);
            levels[i] = (byte)Math.Clamp(level * 255, 0, 255);
        }
        var wave = new sbyte[Points];
        for (var i = 0; i < wave.Length; i++)
        {
            var place = (double)i / Points * Math.PI * 2;
            var height = 0.5 * Math.Sin(place * 3 + seconds * 4) + 0.3 * Math.Sin(place * 7 - seconds * 6);
            wave[i] = (sbyte)Math.Clamp(height * 127, -127, 127);
        }
        return new VisualFrame(levels, wave);
    }
}

/// <summary>
/// The moments of one stretch of a file, thirty to the second, filled in as it is decoded and
/// read by where the player is. Safe to fill and read at once.
/// </summary>
public sealed class VisualTrack(string path, double start, double length)
{
    public const int PerSecond = 30;
    private readonly List<VisualFrame> _frames = [];

    public string Path { get; } = path;
    public double Start { get; } = start;
    /// <summary>The most this stretch will hold, in seconds.</summary>
    public double Length { get; } = length;

    /// <summary>How far into the file has been decoded.</summary>
    public double End
    {
        get
        {
            lock (_frames) return Start + (double)_frames.Count / PerSecond;
        }
    }

    public bool Finished { get; internal set; }

    public void Add(VisualFrame frame)
    {
        lock (_frames) _frames.Add(frame);
    }

    /// <summary>Null when that moment isn't here (yet).</summary>
    public VisualFrame? At(double seconds)
    {
        var index = (int)Math.Floor((seconds - Start) * PerSecond);
        lock (_frames) return index >= 0 && index < _frames.Count ? _frames[index] : null;
    }
}
