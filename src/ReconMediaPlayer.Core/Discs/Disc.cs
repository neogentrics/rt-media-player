using System.Security.Cryptography;
using System.Text;

namespace ReconMediaPlayer.Core.Discs;

/// <param name="Location">What the player is given to play this track.</param>
public sealed record DiscSong(int Number, TimeSpan Length, string Location);

/// <summary>An Audio CD in a drive: its tracks, any media files also on it, and a name for that very disc.</summary>
public sealed record Disc(string Drive, string Id, IReadOnlyList<DiscSong> Songs, IReadOnlyList<string> Files);

/// <summary>What kind a disc that isn't an Audio CD is, from the folders on it.</summary>
public enum DiscKind { Dvd, BluRay, Data }

/// <param name="Name">The disc's own name, where it has one.</param>
/// <param name="Root">The folder its files are in.</param>
public sealed record DiscContents(DiscKind Kind, string? Name, string Root);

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

    /// <summary>
    /// Reads the table Windows gives: two bytes of length, the first and last track numbers,
    /// then eight bytes a track, the last being the end of the disc. Addresses are minutes,
    /// seconds and sectors, counted from two seconds before the first sector.
    /// </summary>
    public static DiscToc? FromWindows(byte[] table)
    {
        const int leadOut = 0xAA;
        if (table.Length < 4) return null;
        int first = table[2], last = table[3];
        if (first < 1 || last < first || last > 99) return null;

        List<TocTrack> tracks = [];
        for (var i = 0; i <= last - first + 1; i++)
        {
            var at = 4 + i * 8;
            if (at + 8 > table.Length) return null;
            var number = table[at + 2];
            var sector = (table[at + 5] * 60 + table[at + 6]) * SectorsASecond + table[at + 7] - 150;
            if (number == leadOut) return tracks.Count == 0 ? null : new DiscToc(tracks, sector);
            tracks.Add(new TocTrack(number, sector, (table[at + 1] & 0x04) != 0));
        }
        return null;
    }
}

public static class DiscNaming
{
    /// <summary>A short name made from what tells discs apart, for remembering them.</summary>
    public static string Of(string from) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(from)))[..16];
}
