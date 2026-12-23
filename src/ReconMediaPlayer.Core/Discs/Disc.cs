using System.Security.Cryptography;
using System.Text;

namespace ReconMediaPlayer.Core.Discs;

/// <param name="Location">What the player is given to play this track.</param>
public sealed record DiscSong(int Number, TimeSpan Length, string Location);

/// <summary>An Audio CD in a drive: its tracks, any media files also on it, and a name for that very disc.</summary>
public sealed record Disc(string Drive, string Id, IReadOnlyList<DiscSong> Songs, IReadOnlyList<string> Files);

/// <summary>One line of a disc's table of contents. Sectors are 1/75 of a second.</summary>
public sealed record TocTrack(int Number, int Start, bool Data);

/// <summary>A disc's table of contents: where each track starts and where the last one ends.</summary>
public sealed record DiscToc(IReadOnlyList<TocTrack> Tracks, int End)
{
    public const int SectorsASecond = 75;

    // Between the sound and a data part recorded after it lies a gap that is not sound.
    private const int SessionGap = 11400;

    /// <summary>The sound tracks with their lengths. None when the disc is not an Audio CD.</summary>
    public IReadOnlyList<(int Number, TimeSpan Length)> Sound()
    {
        List<(int, TimeSpan)> found = [];
        for (var i = 0; i < Tracks.Count; i++)
        {
            if (Tracks[i].Data) continue;
            var next = i + 1 < Tracks.Count ? Tracks[i + 1].Start : End;
            if (i + 1 < Tracks.Count && Tracks[i + 1].Data && next - Tracks[i].Start > SessionGap) next -= SessionGap;
            found.Add((Tracks[i].Number, TimeSpan.FromSeconds(Math.Max(0, next - Tracks[i].Start) / (double)SectorsASecond)));
        }
        return found;
    }

    public string Id => DiscNaming.Of(string.Join(' ', Tracks.Select(t => t.Start).Append(End)));
}

public static class DiscNaming
{
    /// <summary>A short name made from what tells discs apart, for remembering them.</summary>
    public static string Of(string from) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(from)))[..16];
}
