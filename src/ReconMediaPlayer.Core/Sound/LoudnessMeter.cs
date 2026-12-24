namespace ReconMediaPlayer.Core.Sound;

/// <summary>
/// How loud a piece of stereo sound at 48 kHz is, by the public ITU-R BS.1770 method: a filter
/// that hears roughly as ears do, then the average of 400 ms blocks, leaving out silence and
/// much quieter passages.
/// </summary>
public sealed class LoudnessMeter
{
    public const int Rate = 48000;
    private const int Step = Rate / 10;

    private readonly Filter[] _left = [Filter.Shelf(), Filter.HighPass()];
    private readonly Filter[] _right = [Filter.Shelf(), Filter.HighPass()];
    // The energy of each finished 100 ms; a block is four of them.
    private readonly List<double> _steps = [];
    private double _sum;
    private int _count;
    private int _peak;

    /// <summary>The largest sample heard, where 1 is as large as a sample can be.</summary>
    public double Peak => _peak / 32768.0;

    public long Frames { get; private set; }

    /// <param name="samples">Left and right by turns.</param>
    public void Add(ReadOnlySpan<short> samples)
    {
        for (var i = 0; i + 1 < samples.Length; i += 2)
        {
            _peak = Math.Max(_peak, Math.Max(Math.Abs((int)samples[i]), Math.Abs((int)samples[i + 1])));
            var left = _left[1].Next(_left[0].Next(samples[i] / 32768.0));
            var right = _right[1].Next(_right[0].Next(samples[i + 1] / 32768.0));
            _sum += left * left + right * right;
            Frames++;
            if (++_count < Step) continue;
            _steps.Add(_sum / Step);
            _sum = 0;
            _count = 0;
        }
    }

    /// <summary>In LUFS; null when there was nothing to hear.</summary>
    public double? Loudness
    {
        get
        {
            var blocks = new List<double>();
            for (var i = 3; i < _steps.Count; i++)
                blocks.Add((_steps[i] + _steps[i - 1] + _steps[i - 2] + _steps[i - 3]) / 4);
            var audible = blocks.Where(e => e > 0 && Level(e) > -70).ToList();
            if (audible.Count == 0) return null;
            var gate = Level(audible.Average()) - 10;
            return Level(audible.Where(e => Level(e) > gate).Average());
        }
    }

    private static double Level(double energy) => -0.691 + 10 * Math.Log10(energy);

    private sealed class Filter(double b0, double b1, double b2, double a1, double a2)
    {
        private double _x1, _x2, _y1, _y2;

        // The two stages of the standard's filter, as it gives them for 48 kHz.
        public static Filter Shelf() => new(1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585);

        public static Filter HighPass() => new(1, -2, 1, -1.99004745483398, 0.99007225036621);

        public double Next(double x)
        {
            var y = b0 * x + b1 * _x1 + b2 * _x2 - a1 * _y1 - a2 * _y2;
            (_x2, _x1, _y2, _y1) = (_x1, x, _y1, y);
            return y;
        }
    }
}
