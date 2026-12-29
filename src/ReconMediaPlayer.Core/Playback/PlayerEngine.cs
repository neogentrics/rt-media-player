using System.Globalization;
using System.Runtime.InteropServices;
using LibVLCSharp.Shared;
using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Sound;

namespace ReconMediaPlayer.Core.Playback;

public enum PlayerState
{
    Stopped,
    Opening,
    Playing,
    Paused,
    Ended,
    Failed
}

/// <summary>
/// Plays one local file, web address or disc track at a time. Events arrive on engine threads: a handler must move to
/// another thread before calling back into the player. Late messages can arrive after
/// <see cref="Dispose"/>, so everything is safe to call then: the native player is gone, and
/// touching it would crash the app.
/// </summary>
public sealed partial class PlayerEngine : IDisposable
{
    public const double MinSpeed = 0.5;
    public const double MaxSpeed = 3.0;
    private string _output = "";
    private double _fade = 1;
    private static readonly TimeSpan DiscStopWait = TimeSpan.FromSeconds(1.5);

    private readonly string[] _extraOptions;
    private LibVLC _vlc = null!;
    private MediaPlayer _player = null!;
    private Media? _media;
    private int _volume = 80;
    private bool _muted;
    private double _speed = 1.0;
    private SubtitleStyle _style = new();
    private SubtitleStyle _builtStyle = new();
    private bool _hardware, _builtHardware;
    private readonly List<string> _addedSubtitles = [];
    private int? _soundChoice;
    private int? _subtitleChoice;
    private int _starts;
    // Where a start part way through is heading, until the engine reports a time of its own.
    private TimeSpan? _heading;
    private volatile bool _disposed;
    private bool _onDisc;
    // A DVD video being played, and where a start part way through is still to jump to.
    private (DvdTitleStream Stream, StreamMediaInput Input)? _dvd;
    private TimeSpan? _dvdStart;
    private EqualiserChoice? _equaliser;
    private double _level;
    private readonly object _shutdown = new();

    public VideoFrames Video { get; } = new();

    public event Action? StateChanged;
    public event Action? TimeChanged;

    /// <param name="extraOptions">Engine switches, for the tests (for example no sound card).</param>
    public PlayerEngine(params string[] extraOptions)
    {
        Initialise();
        _extraOptions = extraOptions;
        Build();
    }

    private bool NeedsRebuild => _style != _builtStyle || _hardware != _builtHardware;

    private void Build()
    {
        _builtStyle = _style;
        _builtHardware = _hardware;
        // Hardware video decoding is the person's choice and off until chosen: the engine couldn't
        // draw subtitles on its pictures with it on (seen on a Mac). The Mac's decoder has a
        // switch of its own, which other systems don't know. With it on, the engine uses what the
        // system has and falls back to software for what the system can't do.
        string[] software = _hardware ? []
            : OperatingSystem.IsMacOS() ? ["--avcodec-hw=none", "--no-videotoolbox"]
            : ["--avcodec-hw=none"];
        // We choose the subtitle files ourselves. Their size and colour are only read when the
        // engine starts, so changing them means building it again.
        // On Linux the engine would pick its crudest resampler, and a song that starts a little late
        // then loses half a second of sound. Where this one isn't there, the engine picks its own.
        string[] sound = OperatingSystem.IsLinux() ? ["--audio-resampler=speex_resampler"] : [];
        _vlc = new LibVLC([
            "--quiet", "--no-video-title-show", "--no-metadata-network-access", "--no-sub-autodetect-file",
            FormattableString.Invariant($"--freetype-color={_style.Colour}"),
            FormattableString.Invariant($"--sub-text-scale={_style.Scale}"),
            .. software,
            .. sound,
            .. _extraOptions]);
        var player = _player = new MediaPlayer(_vlc);
        _player.SetVideoFormatCallbacks(SetFormat, CleanUpFormat);
        _player.SetVideoCallbacks(LockFrame, UnlockFrame, DisplayFrame);
        // A new player starts plain: give it what was chosen.
        if (_output.Length > 0) _player.SetOutputDevice(_output);
        if (_equaliser is not null || _level != 0) ApplyEqualiser();

        // A player given up on (see StopPlayer) may still speak: it is not listened to.
        _player.Playing += (_, _) =>
        {
            if (player != _player) return;
            Change(PlayerState.Playing);
            // The sound output only exists once playing, and forgets these between files.
            var start = _starts;
            ThreadPool.QueueUserWorkItem(_ => ApplySettings(start));
        };
        _player.Paused += (_, _) =>
        {
            if (player == _player) Change(PlayerState.Paused);
        };
        _player.EndReached += (_, _) =>
        {
            if (player != _player) return;
            // A DVD that stopped because it couldn't be read didn't come to its end.
            if (_dvd is { Stream.CantPlay: true }) Change(PlayerState.Failed);
            else if (_disc is not null)
            {
                // On a disc with menus one stretch ends and the next begins; the disc hasn't ended.
                var number = _sceneNumber;
                Post(() => SceneEnded(number));
            }
            else Change(PlayerState.Ended);
        };
        _player.EncounteredError += (_, _) =>
        {
            if (player == _player) Change(PlayerState.Failed);
        };
        _player.TimeChanged += (_, e) =>
        {
            if (player != _player) return;
            if (e.Time > 0 && _dvdStart is null) _heading = null;
            TimeChanged?.Invoke();
        };
        _player.LengthChanged += (_, e) =>
        {
            if (player != _player) return;
            if (e.Length > 0) HasLength = true;
            TimeChanged?.Invoke();
        };
    }

    public PlayerState State { get; private set; }

    public string? Path { get; private set; }

    /// <summary>The engine's own version, for About and bug reports.</summary>
    public string? EngineVersion
    {
        get
        {
            try { return _disposed ? null : _vlc.Version; }
            catch (Exception) { return null; }
        }
    }

    /// <summary>
    /// True once the engine has worked out how long the current file is. A broken file can
    /// "end" like a good one, but never gets this far.
    /// </summary>
    public bool HasLength { get; private set; }

    // The engine's own clock is wrong on a DVD, where the time inside the video starts again at
    // every join. Its place in the file is right, and the disc's index says what time that is.
    public TimeSpan Position => _disposed ? TimeSpan.Zero
        : InDiscMenu ? TimeSpan.Zero
        : _heading ?? (_dvd is { } dvd ? dvd.Stream.Title?.TimeAt(_player.Position) ?? TimeSpan.Zero : FromMilliseconds(_player.Time));

    public TimeSpan Duration => _disposed || InDiscMenu ? TimeSpan.Zero
        : _dvd is { } dvd ? dvd.Stream.Title?.Length ?? TimeSpan.Zero : FromMilliseconds(_player.Length);

    /// <summary>How many blocks of sound and pictures have been decoded from the current file.</summary>
    public (int Sound, int Pictures) Decoded
    {
        get
        {
            if (_disposed || _media is null) return (0, 0);
            var statistics = _media.Statistics;
            return (statistics.DecodedAudio, statistics.DecodedVideo);
        }
    }

    /// <summary>Width of one pixel against its height. Not 1 for some DVD-style video.</summary>
    public double PixelAspect
    {
        get
        {
            foreach (var track in (_disposed ? null : _media?.Tracks) ?? [])
            {
                if (track.TrackType != TrackType.Video) continue;
                var video = track.Data.Video;
                if (video.SarNum > 0 && video.SarDen > 0) return (double)video.SarNum / video.SarDen;
            }
            return 1;
        }
    }

    /// <summary>0 to 100.</summary>
    public int Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0, 100);
            if (!_disposed) _player.Volume = Heard;
        }
    }

    /// <summary>Turns the sound down, from 1 to 0, without moving the person's volume.</summary>
    public double Fade
    {
        get => _fade;
        set
        {
            var level = Math.Clamp(value, 0, 1);
            if (level == _fade) return;
            _fade = level;
            if (!_disposed) _player.Volume = Heard;
        }
    }

    private int Heard => (int)Math.Round(_volume * _fade);

    /// <summary>The chapters the file has inside it, once it is playing.</summary>
    public IReadOnlyList<Chapter> FileChapters
    {
        get
        {
            if (_disposed || State is not (PlayerState.Playing or PlayerState.Paused)) return [];
            if (_dvd is { } dvd)
                return dvd.Stream.Title is { Chapters.Count: > 1 } title ? title.Chapters.Select(start => new Chapter("", start)).ToList() : [];
            if (_player.ChapterCount < 2) return [];
            return _player.FullChapterDescriptions()
                .Select(c => new Chapter(c.Name ?? "", TimeSpan.FromMilliseconds(Math.Max(0, c.TimeOffset))))
                .OrderBy(c => c.Start)
                .ToList();
        }
    }

    public bool Muted
    {
        get => _muted;
        set
        {
            _muted = value;
            if (!_disposed) _player.Mute = value;
        }
    }

    /// <summary>The places sound can go, as the engine names them: an id to keep and words to show.</summary>
    public IReadOnlyList<(string Id, string Name)> OutputDevices() => _disposed
        ? []
        : _player.AudioOutputDeviceEnum
            .Where(d => !string.IsNullOrEmpty(d.DeviceIdentifier))
            .Select(d => (d.DeviceIdentifier, string.IsNullOrWhiteSpace(d.Description) ? d.DeviceIdentifier : d.Description))
            .ToList();

    /// <summary>Empty for the computer's own choice.</summary>
    public string OutputDevice
    {
        get => _output;
        set
        {
            var chosen = value ?? "";
            if (_disposed || chosen == _output) return;
            _output = chosen;
            _player.SetOutputDevice(chosen);
        }
    }

    /// <summary>Null for the sound as it is. Takes effect at once.</summary>
    public EqualiserChoice? Equaliser
    {
        get => _equaliser?.Copy();
        set
        {
            if (_disposed) return;
            _equaliser = value is null ? null : EqualiserChoice.Sound(value);
            ApplyEqualiser();
        }
    }

    /// <summary>Turns this file up or down, in decibels, apart from the person's volume.</summary>
    public double Level
    {
        get => _level;
        set
        {
            var level = double.IsFinite(value) ? value : 0;
            if (_disposed || level == _level) return;
            _level = level;
            ApplyEqualiser();
        }
    }

    // The engine's equaliser does both jobs: its preamp is exact in decibels, and 12 is "as it is".
    private void ApplyEqualiser()
    {
        if (_equaliser is null && Math.Abs(_level) < 0.05)
        {
            _player.UnsetEqualizer();
            return;
        }
        using var equaliser = new Equalizer();
        equaliser.SetPreamp((float)Math.Clamp(12 + (_equaliser?.Preamp ?? 0) + _level, -20, 20));
        for (var band = 0; band < EqualiserChoice.BandCount; band++)
            equaliser.SetAmp(_equaliser?.Bands[band] ?? 0, (uint)band);
        _player.SetEqualizer(equaliser);
    }

    /// <summary>The ready-made settings the engine brings.</summary>
    public static IReadOnlyList<EqualiserPreset> EqualiserPresets()
    {
        List<EqualiserPreset> presets = [];
        using var any = new Equalizer();
        for (uint i = 0; i < any.PresetCount; i++)
        {
            using var preset = new Equalizer(i);
            var choice = new EqualiserChoice { Preamp = preset.Preamp - 12 };
            for (uint band = 0; band < EqualiserChoice.BandCount; band++) choice.Bands[band] = preset.Amp(band);
            presets.Add(new EqualiserPreset(any.PresetName(i) ?? "", EqualiserChoice.Sound(choice)));
        }
        return presets;
    }

    /// <summary>The middle of each band, in hertz.</summary>
    public static IReadOnlyList<float> EqualiserFrequencies()
    {
        using var any = new Equalizer();
        return Enumerable.Range(0, EqualiserChoice.BandCount).Select(i => any.BandFrequency((uint)i)).ToList();
    }

    private MediaPlayer.LibVLCAudioPlayCb? _capture;

    /// <summary>For tests: what would be heard goes here instead, as mono samples at 48 kHz.</summary>
    internal void Capture(Action<short[]> heard)
    {
        _capture = (_, samples, count, _) =>
        {
            var buffer = new short[count];
            Marshal.Copy(samples, buffer, 0, (int)count);
            heard(buffer);
        };
        _player.SetAudioFormat("S16N", 48000, 1);
        _player.SetAudioCallbacks(_capture, null!, null!, null!, null!);
    }

    /// <summary>0.5 to 3 times normal, with the pitch kept.</summary>
    public double Speed
    {
        get => _speed;
        set
        {
            _speed = Math.Clamp(value, MinSpeed, MaxSpeed);
            if (!_disposed) _player.SetRate((float)_speed);
        }
    }

    /// <param name="subtitles">Subtitle files to load besides those found next to the file.</param>
    /// <param name="from">Where to start.</param>
    public void Open(string path, IEnumerable<string>? subtitles = null, TimeSpan from = default)
    {
        if (_disposed) return;
        var full = WebAddress.Is(path) || DiscAddress.Is(path) ? path : System.IO.Path.GetFullPath(path);
        if (full != Path)
        {
            // Playing the same file again keeps what was chosen for it.
            _addedSubtitles.Clear();
            _soundChoice = _subtitleChoice = null;
        }
        if (subtitles is not null) _addedSubtitles.AddRange(subtitles.Select(System.IO.Path.GetFullPath));
        Path = full;
        Stop(); // so nothing of the file before is carried into this one
        Start(from);
    }

    public IReadOnlyList<TrackInfo> SoundTracks => Named(Tracks(p => p.AudioTrackDescription), title => title.Audio, _dvd?.Stream.SoundStreams);

    public IReadOnlyList<TrackInfo> SubtitleTracks => Named(Tracks(p => p.SpuDescription), title => title.Subtitles, _dvd?.Stream.SubtitleStreams);

    // A DVD's tracks have no names in the video itself; the disc's index gives their languages.
    // The engine numbers them in the order it meets them in the video.
    private IReadOnlyList<TrackInfo> Named(IReadOnlyList<TrackInfo> tracks, Func<DvdTitle, IReadOnlyList<string>> languages, IReadOnlyList<int>? streams)
    {
        if (_dvd?.Stream.Title is not { } title || streams is null) return tracks;
        var codes = languages(title);
        var order = tracks.Select(track => track.Id).Order().ToList();
        return tracks.Select(track => order.IndexOf(track.Id) is var at && at < streams.Count && streams[at] < codes.Count
            && LanguageName(codes[streams[at]]) is { } name ? track with { Name = name } : track).ToList();
    }

    private static string? LanguageName(string code)
    {
        if (code.Length == 0) return null;
        try
        {
            var name = CultureInfo.GetCultureInfo(code).NativeName;
            return name.Length == 0 || name.StartsWith("Unknown", StringComparison.Ordinal) ? null : char.ToUpper(name[0], CultureInfo.CurrentCulture) + name[1..];
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    /// <summary>The number of the sound track being heard.</summary>
    public int SoundTrack
    {
        get => _disposed ? -1 : _player.AudioTrack;
        set
        {
            if (_disposed) return;
            _soundChoice = value;
            _player.SetAudioTrack(value);
        }
    }

    /// <summary>The number of the subtitle track being shown, or -1 for none.</summary>
    public int SubtitleTrack
    {
        get => _disposed ? -1 : _player.Spu;
        set
        {
            if (_disposed) return;
            _subtitleChoice = value;
            _player.SetSpu(value);
        }
    }

    /// <summary>Loads a subtitle file for what is playing, and shows it.</summary>
    public void AddSubtitleFile(string path)
    {
        if (_disposed || Path is null) return;
        var full = System.IO.Path.GetFullPath(path);
        if (AllSubtitles().Contains(full, FileNames)) return;
        _addedSubtitles.Add(full);
        _subtitleChoice = null;
        if (State is PlayerState.Playing or PlayerState.Paused)
            _player.AddSlave(MediaSlaveType.Subtitle, SubtitleFiles.Address(full), true);
    }

    /// <summary>Takes effect at once while playing, otherwise when play next starts.</summary>
    public SubtitleStyle SubtitleStyle
    {
        get => _style;
        set
        {
            if (_disposed || value == _style) return;
            _style = value;
            if (State is PlayerState.Playing or PlayerState.Opening) Start(Position);
        }
    }

    /// <summary>
    /// Decode video on the graphics card where the system can. Off unless chosen. Like the
    /// subtitle style it is read when the engine starts, so it takes effect at once while playing
    /// (from the same place) and otherwise when play next starts.
    /// </summary>
    public bool HardwareDecoding
    {
        get => _hardware;
        set
        {
            if (_disposed || value == _hardware) return;
            _hardware = value;
            if (State is PlayerState.Playing or PlayerState.Opening) Start(Position);
        }
    }

    public void Play()
    {
        if (_disposed) return;
        if (State == PlayerState.Paused)
        {
            if (!NeedsRebuild) _player.SetPause(false);
            else Start(Position);
        }
        else if (State is not (PlayerState.Playing or PlayerState.Opening) && Path is not null) Start(TimeSpan.Zero);
    }

    public void Pause()
    {
        if (!_disposed && State == PlayerState.Playing) _player.SetPause(true);
    }

    public void Stop()
    {
        if (_disposed) return;
        LeaveDisc();
        StopPlayer();
        _heading = null;
        Change(PlayerState.Stopped);
    }

    public void Seek(TimeSpan position)
    {
        // There is no place to seek to in a menu.
        if (_disposed || InDiscMenu) return;
        if (position < TimeSpan.Zero) position = TimeSpan.Zero;
        _heading = null;
        if (State is PlayerState.Playing or PlayerState.Paused)
        {
            if (_dvd is not { } dvd) _player.Time = (long)position.TotalMilliseconds;
            else if (dvd.Stream.Title is { } title)
            {
                // The new place is told only once the video moves again.
                if (State == PlayerState.Paused) _heading = position;
                _player.Position = (float)title.FractionAt(position);
            }
        }
        else if (State == PlayerState.Ended) Start(position);
    }

    public void Dispose()
    {
        lock (_shutdown)
        {
            if (_disposed) return;
            _disposed = true;
        }
        State = PlayerState.Stopped;
        Release();
        Video.Free();
    }

    private void Start(TimeSpan from)
    {
        if (DvdAddress.TryParse(Path, out var folder, out var named) && named == 0)
        {
            StartDisc(folder);
            return;
        }
        if (State is PlayerState.Playing or PlayerState.Paused && from > TimeSpan.Zero)
        {
            // Starting the same file part way through: keep the tracks as they are.
            _soundChoice = _player.AudioTrack;
            _subtitleChoice = _player.Spu;
        }
        lock (_shutdown)
        {
            _starts++;
            if (NeedsRebuild)
            {
                Release();
                Build();
            }
            // A finished player has to be stopped before it will start again.
            else StopPlayer();
        }
        _heading = from > TimeSpan.Zero ? from : null;
        // Said at once, so a late message about the file before is not taken for this one.
        HasLength = false;
        Change(PlayerState.Opening);
        _media?.Dispose();
        DropDvd();
        var web = WebAddress.Is(Path);
        _onDisc = AudioCd.TryParse(Path, out var drive, out var track);
        var dvdTitle = 0;
        if (!_onDisc && DvdAddress.TryParse(Path, out var root, out dvdTitle))
        {
            _onDisc = true;
            var stream = new DvdTitleStream(root, dvdTitle);
            _dvd = (stream, new StreamMediaInput(stream));
            _media = new Media(_vlc, _dvd.Value.Input);
            _media.AddOption(":no-ps-trust-timestamps");
            _dvdStart = from > TimeSpan.Zero ? from : null;
        }
        else if (_onDisc)
        {
            _media = new Media(_vlc, AudioCd.EngineAddress(drive), FromType.FromLocation);
            _media.AddOption(FormattableString.Invariant($":cdda-track={track}"));
            // Names are only ever read from the disc itself.
            _media.AddOption(":no-metadata-network-access");
        }
        else _media = web ? new Media(_vlc, new Uri(Path!)) : new Media(_vlc, Path!, FromType.FromPath);
        foreach (var subtitle in AllSubtitles())
            _media.AddSlave(MediaSlaveType.Subtitle, 4, SubtitleFiles.Address(subtitle));
        if (from > TimeSpan.Zero && _dvd is null)
            _media.AddOption(FormattableString.Invariant($":start-time={from.TotalSeconds:F3}"));
        if (!(web || _onDisc || File.Exists(Path)) || !_player.Play(_media)) Change(PlayerState.Failed);
    }

    // A file found beside the video may also have been picked by hand.
    private IEnumerable<string> AllSubtitles() =>
        (WebAddress.Is(Path) || DiscAddress.Is(Path) ? [] : SubtitleFiles.Beside(Path!)).Concat(_addedSubtitles).Distinct(FileNames);

    private static StringComparer FileNames =>
        OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

    // A worn or scratched disc can keep the engine busy for a long time, and stopping waits for
    // it. Past a moment, that player is left to finish on its own and a new one takes its place.
    private void StopPlayer()
    {
        if (!_onDisc)
        {
            _player.Stop();
            return;
        }
        var (vlc, player, media, dvd) = (_vlc, _player, _media, _dvd);
        var stopping = Task.Run(player.Stop);
        if (stopping.Wait(DiscStopWait)) return;
        _media = null;
        _dvd = null;
        _onDisc = false;
        Build();
        _ = stopping.ContinueWith(_ =>
        {
            player.Dispose();
            media?.Dispose();
            dvd?.Input.Dispose();
            dvd?.Stream.Dispose();
            vlc.Dispose();
        }, TaskScheduler.Default);
    }

    private void Release()
    {
        StopPlayer();
        _player.Dispose();
        _media?.Dispose();
        _media = null;
        DropDvd();
        _vlc.Dispose();
    }

    private void DropDvd()
    {
        _dvdStart = null;
        if (_dvd is not { } dvd) return;
        _dvd = null;
        dvd.Input.Dispose();
        dvd.Stream.Dispose();
    }

    private void ApplySettings(int start)
    {
        // The tracks can appear a moment after playing starts, and the sound output opens later
        // still: until then a volume or a mute can be let go by. So both are said again, often at
        // first, until the sound has had time to start.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(5))
        {
            lock (_shutdown)
            {
                if (_disposed || start != _starts) return;
                _player.Volume = Heard;
                _player.Mute = _muted;
                if (Math.Abs(_player.Rate - (float)_speed) > 0.001f) _player.SetRate((float)_speed);

                var done = true;
                if (_dvdStart is { } jump)
                {
                    if (_dvd?.Stream.Title is { } title && _player.IsSeekable)
                    {
                        _player.Position = (float)title.FractionAt(jump);
                        _dvdStart = null;
                    }
                    else done = false;
                }
                if (_soundChoice is { } sound && _player.AudioTrack != sound) done &= _player.SetAudioTrack(sound);
                if (_subtitleChoice is { } subtitle && !InDiscMenu && _player.Spu != subtitle) done &= _player.SetSpu(subtitle);
                done &= ApplyDiscTracks();
                if (done && clock.Elapsed > TimeSpan.FromSeconds(2)) return;
            }
            Thread.Sleep(clock.Elapsed < TimeSpan.FromSeconds(1) ? 20 : 100);
        }
    }

    private IReadOnlyList<TrackInfo> Tracks(Func<MediaPlayer, LibVLCSharp.Shared.Structures.TrackDescription[]> read)
    {
        if (_disposed || State is not (PlayerState.Playing or PlayerState.Paused)) return [];
        // -1 is the engine's "off".
        return read(_player).Where(t => t.Id != -1).Select(t => new TrackInfo(t.Id, t.Name)).ToList();
    }

    private void Change(PlayerState state)
    {
        State = state;
        StateChanged?.Invoke();
    }

    private static TimeSpan FromMilliseconds(long ms) => TimeSpan.FromMilliseconds(Math.Max(0, ms));

    private static void Initialise()
    {
        // Every released copy carries its own engine: Windows beside the app, Mac and Linux in
        // vlc/. A developer's build on Mac or Linux has none and uses the system's VLC.
        // RMP_LIBVLC_DIR points elsewhere.
        var folder = Environment.GetEnvironmentVariable("RMP_LIBVLC_DIR");
        var own = System.IO.Path.Combine(AppContext.BaseDirectory, "vlc");
        if (!OperatingSystem.IsWindows() && !Directory.Exists(System.IO.Path.Combine(own, "lib"))) own = null;
        if (OperatingSystem.IsLinux())
        {
            // LibVLC finds its plug-ins beside itself, so loading it from there is all it takes.
            if (own is null) FindSystemVlc();
            else UseLinuxEngine(System.IO.Path.Combine(own, "lib"));
        }
        if (OperatingSystem.IsMacOS() && string.IsNullOrEmpty(folder)) folder = UseMacEngine(own);
        LibVLCSharp.Shared.Core.Initialize(string.IsNullOrEmpty(folder) ? null : folder);
    }

    /// <summary>The Mac's own copy of the engine, or else the one inside VLC.app; null for neither.</summary>
    private static string? UseMacEngine(string? own)
    {
        var found = own ?? MacVlc.Find("/Applications", System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Applications"));
        if (found is null) return null;
        // The engine reads this with the system's getenv, which Environment.SetEnvironmentVariable
        // doesn't reach on a Mac.
        _ = setenv("VLC_PLUGIN_PATH", System.IO.Path.Combine(found, "plugins"), 1);
        return System.IO.Path.Combine(found, "lib");
    }

    [DllImport("libSystem.B.dylib")]
    private static extern int setenv(string name, string value, int overwrite);

    private static int _lookingForVlc;

    private static void UseLinuxEngine(string lib)
    {
        if (Interlocked.Exchange(ref _lookingForVlc, 1) != 0) return;
        NativeLibrary.Load(System.IO.Path.Combine(lib, "libvlccore.so.9"));
        var libvlc = NativeLibrary.Load(System.IO.Path.Combine(lib, "libvlc.so.5"));
        NativeLibrary.SetDllImportResolver(typeof(LibVLC).Assembly, (name, _, _) =>
            name is "libvlc" or "libvlc.so" ? libvlc : IntPtr.Zero);
    }

    // A distribution's VLC brings libvlc.so.5. The unnumbered name only comes with the
    // developer package, which nobody who just wants to play a song has.
    private static void FindSystemVlc()
    {
        if (Interlocked.Exchange(ref _lookingForVlc, 1) != 0) return;
        try
        {
            NativeLibrary.SetDllImportResolver(typeof(LibVLC).Assembly, (name, _, _) =>
                name is "libvlc" or "libvlc.so" && NativeLibrary.TryLoad("libvlc.so.5", out var found) ? found : IntPtr.Zero);
        }
        catch (InvalidOperationException)
        {
            // The assembly already has a way of finding it.
        }
    }

    private uint SetFormat(ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines)
    {
        Marshal.Copy("RV32"u8.ToArray(), 0, chroma, 4);
        (width, height) = VisibleSize(width, height);
        pitches = width * 4;
        lines = height;
        Video.Allocate((int)width, (int)height);
        return 1;
    }

    /// <summary>
    /// The engine offers the decoder's frame size, which is often rounded up (1090 rows for a
    /// 1080 picture). Asking for the file's own size keeps the padding out of the picture.
    /// </summary>
    private (uint Width, uint Height) VisibleSize(uint width, uint height)
    {
        foreach (var track in _media?.Tracks ?? [])
        {
            if (track.TrackType != TrackType.Video) continue;
            var (w, h) = (track.Data.Video.Width, track.Data.Video.Height);
            if (Fits(w, h)) return (w, h);
            if (Fits(h, w)) return (h, w); // a phone video turned on its side
        }
        return (width, height);

        bool Fits(uint w, uint h) => w > 0 && h > 0 && w <= width && h <= height && width - w < 64 && height - h < 64;
    }

    private void CleanUpFormat(ref IntPtr opaque) => Video.Free();

    private IntPtr LockFrame(IntPtr opaque, IntPtr planes)
    {
        Marshal.WriteIntPtr(planes, Video.Lock());
        return IntPtr.Zero;
    }

    private void UnlockFrame(IntPtr opaque, IntPtr picture, IntPtr planes) => Video.Unlock();

    private void DisplayFrame(IntPtr opaque, IntPtr picture) => Video.Show();
}
