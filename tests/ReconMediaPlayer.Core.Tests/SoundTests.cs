using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Sound;

namespace ReconMediaPlayer.Core.Tests;

public sealed class SoundTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-sound-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static short Sample(double hertz, double loudest, long at, int rate) =>
        (short)Math.Round(Math.Sin(2 * Math.PI * hertz * at / rate) * loudest * 32767);

    private static double Decibels(double decibels) => Math.Pow(10, decibels / 20);

    // A made-up tone, the same in both ears.
    private string Tone(string name, double hertz, double decibels, int seconds = 4)
    {
        var path = Path.Combine(_folder, name);
        using var file = new BinaryWriter(File.Create(path));
        var bytes = 48000 * seconds * 4;
        file.Write("RIFF"u8); file.Write(36 + bytes); file.Write("WAVEfmt "u8); file.Write(16); file.Write((short)1);
        file.Write((short)2); file.Write(48000); file.Write(192000); file.Write((short)4); file.Write((short)16);
        file.Write("data"u8); file.Write(bytes);
        for (var i = 0; i < 48000 * seconds; i++)
        {
            var sample = Sample(hertz, Decibels(decibels), i, 48000);
            file.Write(sample);
            file.Write(sample);
        }
        return path;
    }

    // What would be heard from the file, as decibels under full scale.
    private async Task<double> Heard(string path, EqualiserChoice? equaliser = null, double level = 0)
    {
        using var engine = new PlayerEngine("--aout=dummy");
        double sum = 0;
        long count = 0;
        engine.Capture(samples =>
        {
            foreach (var s in samples)
            {
                sum += s / 32768.0 * (s / 32768.0);
                count++;
            }
        });
        engine.Volume = 100; // as recorded: the volume is put on a moment after playing starts
        engine.Equaliser = equaliser;
        engine.Level = level;
        engine.Open(path);
        for (var i = 0; i < 300 && engine.State is not (PlayerState.Ended or PlayerState.Failed); i++) await Task.Delay(100);
        Assert.Equal(PlayerState.Ended, engine.State);
        Assert.True(count > 48000, "nothing was heard");
        return 10 * Math.Log10(sum / count);
    }

    private static EqualiserChoice Band(int band, float decibels)
    {
        var choice = new EqualiserChoice();
        choice.Bands[band] = decibels;
        return choice;
    }

    [Fact]
    public async Task ABandAtTwelveDecibelsRaisesItsToneByTwelve()
    {
        var tone = Tone("1k.wav", 1000, -24);
        using var _ = new PlayerEngine("--aout=dummy");
        var band = PlayerEngine.EqualiserFrequencies().ToList().IndexOf(1000);
        Assert.True(band >= 0, string.Join(", ", PlayerEngine.EqualiserFrequencies()));

        var plain = await Heard(tone);
        var flat = await Heard(tone, new EqualiserChoice());
        var raised = await Heard(tone, Band(band, 12));

        Assert.InRange(flat - plain, -0.3, 0.3);
        Assert.InRange(raised - plain, 11.5, 12.5);
    }

    [Fact]
    public async Task TheLevelIsExactInDecibels()
    {
        var tone = Tone("level.wav", 1000, -20);

        var plain = await Heard(tone);

        Assert.InRange(await Heard(tone, level: -9) - plain, -9.3, -8.7);
        Assert.InRange(await Heard(tone, level: 6) - plain, 5.7, 6.3);
    }

    [Fact]
    public void TheEngineBringsReadyMadeSettings()
    {
        using var _ = new PlayerEngine("--aout=dummy");

        var presets = PlayerEngine.EqualiserPresets();

        Assert.Contains(presets, p => p.Name == "Rock");
        var flat = presets.Single(p => p.Name == "Flat").Choice;
        Assert.Equal(0, flat.Preamp);
        Assert.All(flat.Bands, b => Assert.Equal(0, b));
    }

    [Fact]
    public void TheMeterAgreesWithTheStandard()
    {
        // BS.1770: a full-scale 997 Hz tone in one ear is -3.01 LUFS, so -20 dB in both is -20.
        var meter = new LoudnessMeter();
        var samples = new short[48000 * 2 * 3];
        for (var i = 0; i < samples.Length / 2; i++) samples[i * 2] = samples[i * 2 + 1] = Sample(997, Decibels(-20), i, 48000);

        meter.Add(samples);

        Assert.InRange(meter.Loudness!.Value, -20.2, -19.8);
        Assert.InRange(meter.Peak, 0.099, 0.101);
        Assert.Null(new LoudnessMeter().Loudness);
    }

    [Fact]
    public async Task MeasuringTwoFilesBringsThemToTheSameLoudness()
    {
        var quiet = Tone("quiet.wav", 997, -30);
        var loud = Tone("loud.wav", 997, -10);
        using var _ = new PlayerEngine("--aout=dummy");
        using var reader = new LoudnessReader();
        var shelf = new SoundShelf(_folder);

        foreach (var file in new[] { quiet, loud })
        {
            var measured = await reader.Read(file);
            Assert.NotNull(measured);
            Assert.InRange(measured.Seconds, 3.8, 4.2);
            shelf.Keep(file, measured, "Made Up");
        }
        var quietGain = EvenVolume.Gain(EvenVolumeMode.Track, quiet, MediaTags.None, shelf);
        var loudGain = EvenVolume.Gain(EvenVolumeMode.Track, loud, MediaTags.None, shelf);

        Assert.InRange(shelf.Measurement(quiet)!.Loudness!.Value, -30.4, -29.6);
        Assert.InRange(shelf.Measurement(loud)!.Loudness!.Value, -10.4, -9.6);
        // The quiet one stops at the most the player turns up; the loud one comes down to the target.
        Assert.Equal(8, quietGain, 1);
        Assert.InRange(loudGain, -8.4, -7.6);
        // As one album, both are moved by the same amount.
        Assert.Equal(EvenVolume.Gain(EvenVolumeMode.Album, quiet, MediaTags.None, shelf),
            EvenVolume.Gain(EvenVolumeMode.Album, loud, MediaTags.None, shelf), 3);
    }

    [Fact]
    public void TagsComeBeforeTheMeasurementAndTurningUpNeverClips()
    {
        var shelf = new SoundShelf(null);
        var tags = MediaTags.None with { TrackGain = -6.5, AlbumGain = -4, TrackPeak = 1 };

        Assert.Equal(-6.5, EvenVolume.Gain(EvenVolumeMode.Track, "a.flac", tags, shelf));
        Assert.Equal(-4, EvenVolume.Gain(EvenVolumeMode.Album, "a.flac", tags, shelf));
        Assert.Equal(0, EvenVolume.Gain(EvenVolumeMode.Off, "a.flac", tags, shelf));
        // The loudest sample is half of full scale: there is room for 6 dB, not 7.
        Assert.Equal(6.02, EvenVolume.Gain(EvenVolumeMode.Track, "a.flac", tags with { TrackGain = 7, TrackPeak = 0.5 }, shelf), 2);
    }

    [Fact]
    public void ChoicesForAFileAreKeptAndAChangedFileIsMeasuredAgain()
    {
        var file = Tone("kept.wav", 440, -20, seconds: 1);
        var shelf = new SoundShelf(_folder);
        shelf.Keep(file, Band(3, 5));
        shelf.Keep(file, new Measured(-20, 0.1, 1), null);
        shelf.Save();

        var again = new SoundShelf(_folder);
        Assert.Equal(5, again.Equaliser(file)!.Bands[3]);
        Assert.NotNull(again.Measurement(file));

        File.AppendAllText(file, "more");
        Assert.Null(again.Measurement(file));
        again.Keep(file, null);
        Assert.Null(again.Equaliser(file));
    }

    [Fact]
    public void ADamagedFileIsStartedOver()
    {
        File.WriteAllText(Path.Combine(_folder, "sound.json"), "not this");

        Assert.Null(new SoundShelf(_folder).Equaliser("a.mp3"));
        Assert.Equal(EqualiserChoice.MaxPreamp, EqualiserChoice.Sound(new EqualiserChoice { Preamp = 99 }).Preamp);
    }
}
