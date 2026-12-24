using System.Diagnostics;
using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace ReconMediaPlayer.Core.Sound;

/// <summary>What measuring a file found.</summary>
public sealed record Measured(double Loudness, double Peak, double Seconds);

/// <summary>
/// Measures a file by having the engine decode it, unheard, at four times its speed. The file
/// is only read. A busy computer can't always keep that up and the engine then skips sound, so a
/// file that came through short is measured again more slowly.
/// </summary>
public sealed class LoudnessReader : IDisposable
{
    private static readonly TimeSpan Stuck = TimeSpan.FromSeconds(15);
    private readonly LibVLC _vlc = new("--quiet", "--no-video", "--no-audio-time-stretch",
        "--no-metadata-network-access", "--no-sub-autodetect-file");

    /// <summary>Null for a file with no sound that can be read.</summary>
    public async Task<Measured?> Read(string path, CancellationToken cancel = default)
    {
        for (var speed = 4; ; speed /= 2)
        {
            var (measured, length) = await Read(path, speed, cancel).ConfigureAwait(false);
            // Nearly all of it is as good as all of it for loudness.
            if (measured is null || speed == 1 || measured.Seconds >= length - Math.Max(0.3, length * 0.03))
                return measured;
        }
    }

    private async Task<(Measured?, double Length)> Read(string path, int speed, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var meter = new LoudnessMeter();
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var heard = Stopwatch.StartNew();
        var buffer = Array.Empty<short>();
        using var media = new Media(_vlc, Path.GetFullPath(path), FromType.FromPath);
        using var player = new MediaPlayer(_vlc);
        // Four times the speed into four times the rate keeps every bit of the sound: each
        // sample that arrives is 1/48000 of a second of the file.
        player.SetAudioFormat("S16N", (uint)(LoudnessMeter.Rate * speed), 2);
        MediaPlayer.LibVLCAudioPlayCb play = (_, samples, count, _) =>
        {
            var length = (int)count * 2;
            if (buffer.Length < length) buffer = new short[length];
            Marshal.Copy(samples, buffer, 0, length);
            meter.Add(buffer.AsSpan(0, length));
            heard.Restart();
        };
        player.SetAudioCallbacks(play, null!, null!, null!, null!);
        player.EndReached += (_, _) => done.TrySetResult(true);
        player.EncounteredError += (_, _) => done.TrySetResult(false);
        if (!player.Play(media)) return (null, 0);
        player.SetRate(speed);
        var length = 0.0;
        try
        {
            while (!done.Task.IsCompleted)
            {
                await Task.WhenAny(done.Task, Task.Delay(200, cancel)).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
                if (player.Length > 0) length = player.Length / 1000.0;
                if (heard.Elapsed > Stuck) return (null, 0);
            }
        }
        finally
        {
            await Task.Run(player.Stop, CancellationToken.None).ConfigureAwait(false);
            GC.KeepAlive(play);
        }
        if (!done.Task.Result || meter.Loudness is not { } loudness) return (null, 0);
        if (media.Duration > 0) length = media.Duration / 1000.0;
        return (new Measured(loudness, meter.Peak, (double)meter.Frames / LoudnessMeter.Rate), length);
    }

    public void Dispose() => _vlc.Dispose();
}
