namespace ReconMediaPlayer.Core.Visuals;

/// <summary>
/// How loud the sound is in each third of an octave, from 40 Hz to 16 kHz. Below a few hundred
/// hertz the bands are so narrow that a note also lights its neighbours a little.
/// </summary>
public static class Spectrum
{
    public const int Rate = 48000, Window = 4096, Bands = 27;
    private const int Lowest = -14; // bands are counted in thirds of an octave from 1 kHz
    private const double Floor = -60; // decibels below full scale that shows as nothing

    // Blackman-Harris: a single tone stays in its own band instead of spilling along the row.
    private static readonly double[] Shape = Enumerable.Range(0, Window).Select(i =>
    {
        var t = 2 * Math.PI * i / (Window - 1);
        return 0.35875 - 0.48829 * Math.Cos(t) + 0.14128 * Math.Cos(2 * t) - 0.01168 * Math.Cos(3 * t);
    }).ToArray();

    private static readonly double FullScale = Shape.Sum() / 2;

    public static double Centre(int band) => 1000 * Math.Pow(2, (band + Lowest) / 3.0);

    /// <param name="sound">The last <see cref="Window"/> mono samples, from -1 to 1.</param>
    /// <param name="levels">One level for each band, 0 to 255.</param>
    public static void Measure(ReadOnlySpan<float> sound, Span<byte> levels)
    {
        var real = new double[Window];
        var imaginary = new double[Window];
        for (var i = 0; i < Window; i++) real[i] = sound[i] * Shape[i];
        Transform(real, imaginary);
        const double step = (double)Rate / Window;
        var half = Math.Pow(2, 1 / 6.0);
        for (var band = 0; band < Bands; band++)
        {
            var centre = Centre(band);
            var from = (int)Math.Ceiling(centre / half / step);
            var to = (int)Math.Floor(centre * half / step);
            // The lowest bands are narrower than one step: the nearest one speaks for them.
            if (to < from) from = to = (int)Math.Round(centre / step);
            var loudest = 0.0;
            for (var i = from; i <= to && i < Window / 2; i++)
                loudest = Math.Max(loudest, Math.Sqrt(real[i] * real[i] + imaginary[i] * imaginary[i]));
            var decibels = 20 * Math.Log10(loudest / FullScale + 1e-12);
            levels[band] = (byte)Math.Round(Math.Clamp(1 - decibels / Floor, 0, 1) * 255);
        }
    }

    // The usual fast Fourier transform, in place; the length is a power of two.
    private static void Transform(double[] real, double[] imaginary)
    {
        var n = real.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i >= j) continue;
            (real[i], real[j]) = (real[j], real[i]);
            (imaginary[i], imaginary[j]) = (imaginary[j], imaginary[i]);
        }
        for (var length = 2; length <= n; length <<= 1)
        {
            var angle = -2 * Math.PI / length;
            var (stepReal, stepImaginary) = (Math.Cos(angle), Math.Sin(angle));
            for (var start = 0; start < n; start += length)
            {
                var (r, m) = (1.0, 0.0);
                for (var k = start; k < start + length / 2; k++)
                {
                    var other = k + length / 2;
                    var tr = real[other] * r - imaginary[other] * m;
                    var ti = real[other] * m + imaginary[other] * r;
                    (real[other], imaginary[other]) = (real[k] - tr, imaginary[k] - ti);
                    (real[k], imaginary[k]) = (real[k] + tr, imaginary[k] + ti);
                    (r, m) = (r * stepReal - m * stepImaginary, r * stepImaginary + m * stepReal);
                }
            }
        }
    }
}
