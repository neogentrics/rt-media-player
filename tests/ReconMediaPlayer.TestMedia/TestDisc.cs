using System.Buffers.Binary;

namespace ReconMediaPlayer.TestMedia;

/// <summary>A made-up Audio CD as a Mac shows one: a folder with .TOC.plist and one AIFF file a track.</summary>
public static class TestDisc
{
    /// <returns>The folder that stands for the disc.</returns>
    public static string Make(string volumes, string name, params int[] seconds)
    {
        var folder = Directory.CreateDirectory(Path.Combine(volumes, name)).FullName;
        File.WriteAllText(Path.Combine(folder, ".TOC.plist"), "<plist/>");
        for (var track = 0; track < seconds.Length; track++)
            WriteAiff(Path.Combine(folder, $"{track + 1} Audio Track.aiff"), seconds[track], 100 - track * 10);
        return folder;
    }

    private static void WriteAiff(string path, int seconds, int period)
    {
        var frames = seconds * 44100;
        var sound = new byte[frames * 4];
        for (var i = 0; i < frames; i++)
        {
            var value = (short)(i % period < period / 2 ? 3000 : -3000);
            BinaryPrimitives.WriteInt16BigEndian(sound.AsSpan(i * 4), value);
            BinaryPrimitives.WriteInt16BigEndian(sound.AsSpan(i * 4 + 2), value);
        }

        using var file = File.Create(path);
        var header = new byte[54];
        "FORM"u8.CopyTo(header);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), 46 + sound.Length);
        "AIFFCOMM"u8.CopyTo(header.AsSpan(8));
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(16), 18);
        BinaryPrimitives.WriteInt16BigEndian(header.AsSpan(20), 2);          // channels
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(22), frames);
        BinaryPrimitives.WriteInt16BigEndian(header.AsSpan(26), 16);         // bits
        // 44100 as the 80-bit number the format asks for.
        new byte[] { 0x40, 0x0E, 0xAC, 0x44, 0, 0, 0, 0, 0, 0 }.CopyTo(header.AsSpan(28));
        "SSND"u8.CopyTo(header.AsSpan(38));
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(42), 8 + sound.Length);
        file.Write(header);
        file.Write(sound);
    }
}
