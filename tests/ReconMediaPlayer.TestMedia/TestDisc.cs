using System.Text;

namespace ReconMediaPlayer.TestMedia;

/// <summary>A made-up Audio CD as an image: raw CD sound in a .bin, and the .cue that names its tracks.</summary>
public static class TestDisc
{
    private const int SectorBytes = 2352, SectorsASecond = 75;

    /// <returns>The path of the .cue file.</returns>
    public static string Make(string folder, params int[] seconds)
    {
        var cue = Path.Combine(folder, "disc.cue");
        var sheet = new StringBuilder("FILE \"disc.bin\" BINARY\n");
        using var bin = File.Create(Path.Combine(folder, "disc.bin"));
        var sector = 0;
        var samples = new byte[SectorBytes];
        for (var track = 0; track < seconds.Length; track++)
        {
            sheet.Append(FormattableString.Invariant(
                $"  TRACK {track + 1:00} AUDIO\n    INDEX 01 {sector / SectorsASecond / 60:00}:{sector / SectorsASecond % 60:00}:{sector % SectorsASecond:00}\n"));
            // A square wave, a different pitch a track.
            for (var i = 0; i < SectorBytes; i += 4)
            {
                var value = (short)(i / 4 % (100 - track * 10) < 50 - track * 5 ? 3000 : -3000);
                BitConverter.TryWriteBytes(samples.AsSpan(i), value);
                BitConverter.TryWriteBytes(samples.AsSpan(i + 2), value);
            }
            for (var s = 0; s < seconds[track] * SectorsASecond; s++, sector++) bin.Write(samples);
        }
        File.WriteAllText(cue, sheet.ToString());
        return cue;
    }
}
