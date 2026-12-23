using System.Text.RegularExpressions;
using LibVLCSharp.Shared;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>What a disc says about one of its tracks. Any part may be missing.</summary>
public sealed record DiscName(string? Title, string? Artist, string? Album);

/// <summary>
/// Reads the names a disc carries itself (CD-Text), through the engine. Nothing is looked up
/// anywhere else: the engine is told never to reach the network for them.
/// </summary>
public static partial class DiscText
{
    /// <summary>One entry a sound track, in order. Empty when they can't be read in time.</summary>
    public static async Task<IReadOnlyList<DiscName>> Read(string drive, TimeSpan timeout)
    {
        try
        {
            using var vlc = new LibVLC("--quiet", "--no-metadata-network-access");
            using var media = new Media(vlc, AudioCd.EngineAddress(drive), FromType.FromLocation);
            media.AddOption(":no-metadata-network-access");
            var parsed = await media.Parse(MediaParseOptions.ParseNetwork, (int)timeout.TotalMilliseconds);
            if (parsed != MediaParsedStatus.Done) return [];
            using var tracks = media.SubItems;
            List<DiscName> names = [];
            foreach (var track in tracks)
            {
                using (track)
                    names.Add(new DiscName(Given(track.Meta(MetadataType.Title)),
                        Clean(track.Meta(MetadataType.Artist)), Clean(track.Meta(MetadataType.Album))));
            }
            return names;
        }
        catch (VLCException)
        {
            return [];
        }
    }

    // A track the disc doesn't name comes back with the engine's own stand-in.
    internal static string? Given(string? title) => title is not null && StandIn().IsMatch(title) ? null : Clean(title);

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    [GeneratedRegex(@"^Audio CD - Track \d+$")]
    private static partial Regex StandIn();
}
