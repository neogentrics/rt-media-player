namespace ReconMediaPlayer.Core.Playback;

/// <summary>What a file says about itself. Any part may be missing.</summary>
/// <param name="Cover">The picture as stored in the file, not yet checked or decoded.</param>
public sealed record MediaTags(string? Title, string? Artist, string? Album, byte[]? Cover, TimeSpan Length = default)
{
    // Only the library looks at these.
    public string? AlbumArtist { get; init; }
    public string? Genre { get; init; }
    public int Year { get; init; }
    public int Track { get; init; }
    public int Disc { get; init; }
    // ReplayGain, in decibels and as a part of full scale; null when the file says nothing.
    public double? TrackGain { get; init; }
    public double? TrackPeak { get; init; }
    public double? AlbumGain { get; init; }
    public double? AlbumPeak { get; init; }

    private const int MaxText = 300;
    private const int MaxCover = 16 * 1024 * 1024;

    public static MediaTags None { get; } = new(null, null, null, null);

    /// <summary>Never throws: a file with no tags, or broken ones, gives <see cref="None"/>.</summary>
    public static MediaTags Read(string path)
    {
        try
        {
            using var file = TagLib.File.Create(path, TagLib.ReadStyle.Average | TagLib.ReadStyle.PictureLazy);
            var tag = file.Tag;
            return new MediaTags(
                Text(tag.Title),
                Text(string.Join(", ", tag.Performers)) ?? Text(tag.FirstAlbumArtist),
                Text(tag.Album),
                Picture(tag.Pictures),
                InfoHeaderLength(file) ?? file.Properties?.Duration ?? TimeSpan.Zero)
            {
                AlbumArtist = Text(tag.FirstAlbumArtist),
                Genre = Text(tag.FirstGenre),
                Year = (int)Math.Min(tag.Year, 9999u),
                Track = (int)Math.Min(tag.Track, 9999u),
                Disc = (int)Math.Min(tag.Disc, 999u),
                TrackGain = Number(tag.ReplayGainTrackGain),
                TrackPeak = Number(tag.ReplayGainTrackPeak),
                AlbumGain = Number(tag.ReplayGainAlbumGain),
                AlbumPeak = Number(tag.ReplayGainAlbumPeak)
            };
        }
        // The reader meets files from anywhere, and a bad one can fail in many ways.
        catch (Exception)
        {
            return None;
        }
    }

    /// <summary>
    /// The length an MP3's first frame gives in its Xing or "Info" header: the number of frames.
    /// The tag reader only knows "Xing", so for a file with an "Info" header it guesses from the
    /// first frame's bitrate, which for a variable-rate file (silence is the worst case) is far
    /// from the truth. Null when the file has no such header, and the reader's own figure stands.
    /// </summary>
    private static TimeSpan? InfoHeaderLength(TagLib.File file)
    {
        if (file is not TagLib.Mpeg.AudioFile mpeg) return null;
        try
        {
            using var stream = System.IO.File.OpenRead(file.Name);
            stream.Seek(mpeg.InvariantStartPosition, SeekOrigin.Begin);
            var bytes = new byte[4096];
            var read = stream.Read(bytes, 0, bytes.Length);
            for (var i = 0; i + 4 < read && i < 2048; i++)
            {
                if (bytes[i] != 0xFF || (bytes[i + 1] & 0xE0) != 0xE0) continue;
                var version = (bytes[i + 1] >> 3) & 3;       // 3 is MPEG 1, 2 is MPEG 2, 0 is MPEG 2.5
                var layer = (bytes[i + 1] >> 1) & 3;         // 1 is layer III
                var rate = (bytes[i + 2] >> 2) & 3;
                if (version == 1 || layer != 1 || rate == 3) continue;
                var mono = ((bytes[i + 3] >> 6) & 3) == 3;
                var checksum = (bytes[i + 1] & 1) == 0 ? 2 : 0;
                var sampleRate = new[] { 44100, 48000, 32000 }[rate] / (version == 3 ? 1 : version == 2 ? 2 : 4);
                var sideInfo = version == 3 ? (mono ? 17 : 32) : (mono ? 9 : 17);
                var at = i + 4 + checksum + sideInfo;
                if (at + 12 > read) return null;
                var label = System.Text.Encoding.ASCII.GetString(bytes, at, 4);
                if (label is not ("Xing" or "Info") || (bytes[at + 7] & 1) == 0) return null;
                var frames = (long)bytes[at + 8] << 24 | (long)bytes[at + 9] << 16 | (long)bytes[at + 10] << 8 | bytes[at + 11];
                var length = TimeSpan.FromSeconds((double)frames * (version == 3 ? 1152 : 576) / sampleRate);
                return frames > 0 && length < TimeSpan.FromDays(1) ? length : null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        return null;
    }

    private static double? Number(double value) => double.IsFinite(value) ? value : null;

    private static string? Text(string? value)
    {
        var text = value?.ReplaceLineEndings(" ").Replace("\0", "").Trim();
        if (string.IsNullOrEmpty(text)) return null;
        return text.Length > MaxText ? text[..MaxText] : text;
    }

    private static byte[]? Picture(TagLib.IPicture[] pictures)
    {
        // The front cover if one is marked as that, otherwise the first picture.
        var picture = pictures.FirstOrDefault(p => p.Type == TagLib.PictureType.FrontCover)
            ?? pictures.FirstOrDefault(p => p.Type != TagLib.PictureType.NotAPicture);
        var data = picture?.Data?.Data;
        return data is { Length: > 0 and <= MaxCover } ? data : null;
    }
}
