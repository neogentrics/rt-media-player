using System.Diagnostics;
using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Visuals;

namespace ReconMediaPlayer.App.Views;

/// <summary>
/// The sound at the moment the player is at, for whoever is drawing it. Files are read ahead only
/// while something is watching; discs and web addresses can't be read a second time.
/// </summary>
public sealed class VisualFeed(PlayerEngine engine) : IDisposable
{
    private VisualReader? _reader;
    private VisualTrack? _track;
    private readonly Stopwatch _sinceTime = Stopwatch.StartNew(), _sinceRead = Stopwatch.StartNew();
    private TimeSpan _lastTime;
    private int _watching;
    private bool _closed;

    /// <summary>False for a disc or a web address.</summary>
    public bool Available => engine.Path is not { Length: > 0 } path || !WebAddress.Is(path) && !DiscAddress.Is(path);

    public void Watch() => _watching++;

    public void Leave()
    {
        if (--_watching > 0) return;
        _reader?.Stop();
        _track = null;
    }

    public VisualFrame Now()
    {
        if (_closed || engine.State == PlayerState.Stopped || engine.Path is not { Length: > 0 } path || !Available)
            return VisualFrame.Silence;

        // The engine reports the time a few times a second: between reports it is carried on.
        var time = engine.Position;
        if (time != _lastTime)
        {
            _lastTime = time;
            _sinceTime.Restart();
        }
        var seconds = time.TotalSeconds;
        if (engine.State == PlayerState.Playing) seconds += Math.Min(0.5, _sinceTime.Elapsed.TotalSeconds) * engine.Speed;

        var wanted = _track is null || _track.Path != path;
        // Somewhere this reading doesn't reach: before it, after it, or far ahead of it.
        if (!wanted && _sinceRead.Elapsed > TimeSpan.FromSeconds(2))
            wanted = seconds < _track!.Start - 1 || seconds > _track.Start + _track.Length - 1
                     || !_track.Finished && seconds > _track.End + 8;
        if (wanted)
        {
            if (!File.Exists(path)) return VisualFrame.Silence;
            _track = (_reader ??= new VisualReader()).Read(path, seconds - 0.5);
            _sinceRead.Restart();
        }
        return _track!.At(seconds) ?? VisualFrame.Silence;
    }

    public void Dispose()
    {
        _closed = true;
        _reader?.Dispose();
        _reader = null;
    }
}
