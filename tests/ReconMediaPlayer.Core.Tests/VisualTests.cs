using System.Diagnostics;
using ReconMediaPlayer.Core.Visuals;

namespace ReconMediaPlayer.Core.Tests;

public sealed class VisualTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-visual-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static int BandAt(double hertz) =>
        Enumerable.Range(0, Spectrum.Bands).MinBy(b => Math.Abs(Math.Log(Spectrum.Centre(b) / hertz)));

    // Made-up tones, one after another.
    private string Tones(params (double Hertz, int Seconds)[] parts)
    {
        var path = Path.Combine(_folder, "tones.wav");
        using var file = new BinaryWriter(File.Create(path));
        var bytes = 48000 * parts.Sum(p => p.Seconds) * 2;
        file.Write("RIFF"u8); file.Write(36 + bytes); file.Write("WAVEfmt "u8); file.Write(16); file.Write((short)1);
        file.Write((short)1); file.Write(48000); file.Write(96000); file.Write((short)2); file.Write((short)16);
        file.Write("data"u8); file.Write(bytes);
        foreach (var (hertz, seconds) in parts)
            for (var i = 0; i < 48000 * seconds; i++)
                file.Write((short)Math.Round(Math.Sin(2 * Math.PI * hertz * i / 48000) * 16000));
        return path;
    }

    private static void AssertOnly(VisualFrame frame, double hertz)
    {
        var lit = BandAt(hertz);
        Assert.True(frame.Levels[lit] > 200, $"{hertz} Hz shows {frame.Levels[lit]}");
        for (var band = 0; band < Spectrum.Bands; band++)
            if (band != lit) Assert.True(frame.Levels[band] < 40, $"band {Spectrum.Centre(band):0} Hz shows {frame.Levels[band]}");
    }

    [Fact]
    public void ATonesBandLightsAndNoOther()
    {
        Assert.Equal(1000, Spectrum.Centre(BandAt(1000)));
        var sound = new float[Spectrum.Window];
        for (var i = 0; i < sound.Length; i++) sound[i] = (float)(0.5 * Math.Sin(2 * Math.PI * 1000 * i / Spectrum.Rate));
        var levels = new byte[Spectrum.Bands];

        Spectrum.Measure(sound, levels);

        AssertOnly(new VisualFrame(levels, []), 1000);
    }

    [Fact]
    public async Task AFileIsReadAheadAndFoundByWhereThePlayerIs()
    {
        var file = Tones((1000, 3), (4000, 3));
        using var reader = new VisualReader();

        var track = reader.Read(file);
        var waited = Stopwatch.StartNew();
        while (!track.Finished && waited.Elapsed < TimeSpan.FromSeconds(30)) await Task.Delay(50);

        Assert.True(track.Finished);
        // Thirty moments a second. A busy computer may lose the very end.
        Assert.InRange(track.End, 5.5, 6.2);
        AssertOnly(track.At(1.5)!, 1000);
        AssertOnly(track.At(4.5)!, 4000);
        Assert.Null(track.At(60));
        Assert.Contains(track.At(1.5)!.Wave, w => w > 40);
    }

    [Fact]
    public async Task ReadingCanStartPartWayIn()
    {
        var file = Tones((1000, 3), (4000, 3));
        using var reader = new VisualReader();

        var track = reader.Read(file, 3.5);
        var waited = Stopwatch.StartNew();
        while (!track.Finished && waited.Elapsed < TimeSpan.FromSeconds(30)) await Task.Delay(50);

        Assert.Null(track.At(1.5));
        AssertOnly(track.At(4.5)!, 4000);
    }
}
