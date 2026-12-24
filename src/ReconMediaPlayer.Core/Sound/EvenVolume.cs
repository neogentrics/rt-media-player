using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Sound;

public enum EvenVolumeMode
{
    Off,
    Track,
    Album
}

/// <summary>
/// How much to turn a file up or down so that everything sounds about as loud: from its
/// ReplayGain tags, or else from the app's own measurement.
/// </summary>
public static class EvenVolume
{
    /// <summary>The loudness everything is brought to, as ReplayGain 2 has it.</summary>
    public const double Target = -18;
    private const double MinGain = -24, MaxGain = 8;

    /// <summary>In decibels; 0 when nothing is known about the file.</summary>
    public static double Gain(EvenVolumeMode mode, string path, MediaTags tags, SoundShelf shelf)
    {
        if (mode == EvenVolumeMode.Off) return 0;
        var album = mode == EvenVolumeMode.Album;
        if (album && tags.AlbumGain is { } a) return Limited(a, tags.AlbumPeak);
        if (!album && tags.TrackGain is { } t) return Limited(t, tags.TrackPeak);
        if (album && shelf.Album(path) is { } measured) return Limited(Target - measured.Loudness, measured.Peak);
        if (tags.TrackGain is { } track) return Limited(track, tags.TrackPeak);
        if (shelf.Measurement(path) is { Loudness: { } loudness } own) return Limited(Target - loudness, own.Peak);
        return tags.AlbumGain is { } only ? Limited(only, tags.AlbumPeak) : 0;
    }

    // Turning up stops short of where the loudest sample would be cut off.
    private static double Limited(double gain, double? peak)
    {
        if (!double.IsFinite(gain)) return 0;
        if (peak is > 0 and var p && gain > 0) gain = Math.Min(gain, Math.Max(0, -20 * Math.Log10(p)));
        return Math.Clamp(gain, MinGain, MaxGain);
    }
}
