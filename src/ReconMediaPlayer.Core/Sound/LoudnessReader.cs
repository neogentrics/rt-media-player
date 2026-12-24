using System.Diagnostics;
using System.Runtime.InteropServices;
using LibVLCSharp.Shared;

namespace ReconMediaPlayer.Core.Sound;

/// <summary>What measuring a file found.</summary>
public sealed record Measured(double Loudness, double Peak, double Seconds);

/// <summary>
/// Measures a file by having the engine decode it, unheard, at four times its speed. The file
/// is only read.
/// </summary>
public sealed class LoudnessReader : IDisposable
{
    private const int Speed = 4;
    private static readonly TimeSpan Stuck = TimeSpan.FromSeconds(15);
    private readonly LibVLC _vlc = new("--quiet", "--no-video", "--no-audio-time-stretch",
        "--no-metadata-network-access", "--no-sub-autodetect-file");

    /// <summary>Null for a file with no sound that can be read.</summary>
    public async Task<Measured?> Read(string path, CancellationToken cancel = default)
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
        player.SetAudioFormat("S16N", LoudnessMeter.Rate * Speed, 2);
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
        if (!player.Play(media)) return null;
        player.SetRate(Speed);
        try
        {
            while (!done.Task.IsCompleted)
            {
                await Task.WhenAny(done.Task, Task.Delay(200, cancel)).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
                if (heard.Elapsed > Stuck) return null;
            }
        }
        finally
        {
            await Task.Run(player.Stop, CancellationToken.None).ConfigureAwait(false);
            GC.KeepAlive(play);
        }
        if (!done.Task.Result || meter.Loudness is not { } loudness) return null;
        return new Measured(loudness, meter.Peak, (double)meter.Frames / LoudnessMeter.Rate);
    }

    public void Dispose() => _vlc.Dispose();
}
