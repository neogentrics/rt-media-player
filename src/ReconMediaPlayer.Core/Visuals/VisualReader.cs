using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace ReconMediaPlayer.Core.Visuals;

/// <summary>
/// Reads ahead for the visualiser: the engine decodes a file a second time, unheard and faster
/// than it plays, and what is drawn is looked up by where the player is. The sound that is heard
/// is not touched. Used from one thread.
/// </summary>
public sealed class VisualReader : IDisposable
{
    public const int Speed = 4;
    /// <summary>One reading covers this much; memory stays small however long the file.</summary>
    public const double Stretch = 30 * 60;
    private const int Step = Spectrum.Rate / VisualTrack.PerSecond;

    private readonly LibVLC _vlc = new("--quiet", "--no-video", "--no-audio-time-stretch",
        "--no-metadata-network-access", "--no-sub-autodetect-file");
    private MediaPlayer? _player;
    private Media? _media;
    private Task _stopping = Task.CompletedTask;
    private MediaPlayer.LibVLCAudioPlayCb? _play;

    public VisualTrack Read(string path, double from = 0)
    {
        Stop();
        from = Math.Max(0, from);
        var track = new VisualTrack(path, from, Stretch);
        _media = new Media(_vlc, Path.GetFullPath(path), FromType.FromPath);
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        if (from > 0) _media.AddOption(":start-time=" + from.ToString("0.###", invariant));
        _media.AddOption(":stop-time=" + (from + Stretch).ToString("0.###", invariant));
        _player = new MediaPlayer(_vlc);
        // Four times the speed into four times the rate keeps every bit of the sound.
        _player.SetAudioFormat("S16N", Spectrum.Rate * Speed, 1);
        var recent = new float[Spectrum.Window]; // a ring: the oldest is at count % length
        var buffer = Array.Empty<short>();
        long count = 0, first = long.MinValue;
        void Sample(float value)
        {
            recent[count % Spectrum.Window] = value;
            if (++count % Step != 0) return;
            track.Add(Frame(recent, count));
        }
        _play = (_, samples, size, pts) =>
        {
            var length = (int)size;
            if (buffer.Length < length) buffer = new short[length];
            Marshal.Copy(samples, buffer, 0, length);
            // The time stamp says where this block belongs; a busy computer makes the engine
            // skip some, and the gap is filled so what follows stays in step.
            if (first == long.MinValue) first = pts;
            var due = (long)((pts - first) / 1e6 * Speed * Spectrum.Rate);
            while (count + Step < due) Sample(0);
            for (var i = 0; i < length; i++) Sample(buffer[i] / 32768f);
        };
        _player.SetAudioCallbacks(_play, null!, null!, null!, null!);
        _player.EndReached += (_, _) => track.Finished = true;
        _player.EncounteredError += (_, _) => track.Finished = true;
        if (_player.Play(_media)) _player.SetRate(Speed);
        else track.Finished = true;
        return track;
    }

    private static VisualFrame Frame(float[] ring, long count)
    {
        var window = new float[Spectrum.Window];
        var oldest = (int)(count % Spectrum.Window);
        Array.Copy(ring, oldest, window, 0, Spectrum.Window - oldest);
        Array.Copy(ring, 0, window, Spectrum.Window - oldest, oldest);
        var levels = new byte[Spectrum.Bands];
        Spectrum.Measure(window, levels);
        var wave = new sbyte[VisualFrame.Points];
        for (var i = 0; i < wave.Length; i++)
            wave[i] = (sbyte)Math.Clamp(window[Spectrum.Window - Step + i * Step / wave.Length] * 127, -127, 127);
        return new VisualFrame(levels, wave);
    }

    public void Stop()
    {
        if (_player is not { } player) return;
        var media = _media;
        var play = _play;
        _player = null;
        _media = null;
        _play = null;
        // Stopping waits for the engine, so it is not done on the caller's thread.
        _stopping = Task.Run(() =>
        {
            player.Stop();
            player.Dispose();
            media?.Dispose();
            GC.KeepAlive(play);
        });
    }

    public void Dispose()
    {
        Stop();
        _stopping.Wait(TimeSpan.FromSeconds(5));
        _vlc.Dispose();
    }
}
