using System.Text.RegularExpressions;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>
/// For developing and testing without a drive: a disc image (name.cue beside name.bin, raw
/// CD sound) named by RMP_DISC_IMAGE stands in for one. A folder name.files beside it stands
/// for the other files on the disc.
/// </summary>
public sealed partial class ImageDiscDrives(string cue) : IDiscDrives
{
    private const int SectorBytes = 2352;

    public static string? Chosen => Environment.GetEnvironmentVariable("RMP_DISC_IMAGE") is { Length: > 0 } image ? image : null;

    private bool _ejected;

    public IReadOnlyList<string> Drives() => [cue];

    public string? Signature(string drive) => !_ejected && File.Exists(drive)
        ? File.GetLastWriteTimeUtc(drive).Ticks.ToString()
        : null;

    public Disc? Read(string drive)
    {
        if (Signature(drive) is null) return null;
        var bin = Path.ChangeExtension(drive, ".bin");
        if (!File.Exists(bin)) return null;

        List<TocTrack> tracks = [];
        var (number, data) = (0, false);
        foreach (var line in File.ReadLines(drive))
        {
            if (TrackLine().Match(line) is { Success: true } track)
                (number, data) = (int.Parse(track.Groups[1].Value), track.Groups[2].Value != "AUDIO");
            else if (number > 0 && IndexLine().Match(line) is { Success: true } index)
                tracks.Add(new TocTrack(number, int.Parse(index.Groups[1].Value) * 60 * DiscToc.SectorsASecond
                    + int.Parse(index.Groups[2].Value) * DiscToc.SectorsASecond + int.Parse(index.Groups[3].Value), data));
        }
        if (tracks.Count == 0) return null;
        var toc = new DiscToc(tracks, (int)(new FileInfo(bin).Length / SectorBytes));
        var files = Path.ChangeExtension(drive, ".files");
        return DiscDrives.FromToc(drive, toc, Directory.Exists(files) ? files : null);
    }

    public bool Eject(string drive) => _ejected = true;

    /// <summary>Puts the image back in, for the tests.</summary>
    public void Insert() => _ejected = false;

    [GeneratedRegex(@"^\s*TRACK\s+(\d+)\s+(\S+)")]
    private static partial Regex TrackLine();

    [GeneratedRegex(@"^\s*INDEX\s+01\s+(\d+):(\d+):(\d+)")]
    private static partial Regex IndexLine();
}
