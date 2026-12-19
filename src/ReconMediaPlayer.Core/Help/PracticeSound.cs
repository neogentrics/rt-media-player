namespace ReconMediaPlayer.Core.Help;

/// <summary>A short, quiet chime made on the spot for the tutorial, so it needs no file of anyone's.</summary>
public static class PracticeSound
{
    public const string FileName = "rt-media-player-practice-sound.wav";

    public static string Write(string folder)
    {
        const int rate = 22050, seconds = 20;
        var path = Path.Combine(folder, FileName);
        var samples = new short[rate * seconds];
        // Three notes (C, E, G) one after another, each fading out, over and over.
        double[] notes = [261.63, 329.63, 392.0];
        for (var i = 0; i < samples.Length; i++)
        {
            var t = (double)i / rate;
            var slot = (int)(t / 1.0) % notes.Length;
            var within = t % 1.0;
            var fade = Math.Exp(-3 * within);
            samples[i] = (short)(Math.Sin(2 * Math.PI * notes[slot] * t) * fade * 6000);
        }
        using var file = File.Create(path);
        using var writer = new BinaryWriter(file);
        var bytes = samples.Length * 2;
        writer.Write("RIFF"u8);
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(bytes);
        foreach (var s in samples) writer.Write(s);
        return path;
    }
}
