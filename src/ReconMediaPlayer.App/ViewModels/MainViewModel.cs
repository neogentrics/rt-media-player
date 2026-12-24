using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Avalonia.Media;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.App.ViewModels;

/// <param name="Id">A colour family's id. Each has a light and a dark theme.</param>
public sealed partial class ThemeChoice(string id, string label) : ObservableObject
{
    public string Id { get; } = id;

    public string Label { get; } = label;

    /// <summary>The page and accent colours it shows now, for its card in the Theme window.</summary>
    [ObservableProperty] private IBrush _page = Brushes.Transparent;
    [ObservableProperty] private IBrush _accent = Brushes.Transparent;

    /// <summary>On Auto a card shows both versions: the light one on the left, the dark one on the right.</summary>
    public void Paint(ThemeMode mode)
    {
        var family = ReconThemes.Families.First(f => f.Id == Id);
        var light = Skin.For(ReconThemes.Find(family.Light)!, Look.Solid);
        var dark = Skin.For(ReconThemes.Find(family.Dark)!, Look.Solid);
        static Color Of(Rgba c) => Color.FromArgb(255, c.R, c.G, c.B);
        Page = mode switch
        {
            ThemeMode.Light => new SolidColorBrush(Of(light.Page)),
            ThemeMode.Dark => new SolidColorBrush(Of(dark.Page)),
            _ => new LinearGradientBrush
            {
                StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
                EndPoint = new Avalonia.RelativePoint(1, 0, Avalonia.RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Of(light.Page), 0), new GradientStop(Of(light.Page), .5),
                    new GradientStop(Of(dark.Page), .5), new GradientStop(Of(dark.Page), 1)
                }
            }
        };
        Accent = new SolidColorBrush(Of(mode == ThemeMode.Light ? light.Accent : dark.Accent));
    }
}

public enum SaveResult
{
    Saved,
    NeedsName,
    Failed
}

public partial class MainViewModel : ObservableObject
{
    private const string NothingKey = "Open a file or a folder, or drop one here";
    private static string Nothing => Words.T(NothingKey);

    private QueueItem? _shown; // the entry the title and cover are about
    private QueueItem? _resume; // where the last run stopped, until something is played
    private bool _fromEngine;
    private bool _fillingTracks;
    private List<string> _droppedSubtitles = [];
    private readonly List<QueueItem> _asking = []; // on other computers, not yet answered
    private bool _waiting; // nothing starts until the answer
    private bool _over;    // its end or failure has been dealt with
    private int _failures; // files in a row that never played

    public PlayerEngine Engine { get; }

    public PlayQueue Queue { get; } = new();

    /// <summary>The playlist file the queue belongs to, and what in the queue isn't saved yet.</summary>
    public PlaylistFile Playlist { get; } = new();

    /// <summary>The tutorial's practice sound: it is never saved and never counts as a change.</summary>
    public string? PracticePath { get; set; }

    private IEnumerable<QueueItem> Kept => Queue.Items.Where(i => i.Path != PracticePath);

    public bool HasUnsavedPlaylist => Playlist.IsUnsaved(Kept);

    /// <summary>
    /// Asks the window to save the playlist, or have it saved, before the queue is replaced.
    /// False means the person kept it open.
    /// </summary>
    public Func<Task<bool>>? SavePlaylistFirst { get; set; }

    private async void Replacing(Action replace)
    {
        if (HasUnsavedPlaylist && SavePlaylistFirst is not null)
        {
            // What is added while the question is up belongs after the new queue, not the old.
            var after = _afterReplace ??= [];
            var go = await SavePlaylistFirst();
            if (_afterReplace == after) _afterReplace = null;
            if (!go) return;
            replace();
            after.ForEach(add => add());
            return;
        }
        replace();
    }

    private List<Action>? _afterReplace;

    /// <param name="data">The app's folder, for the library and playlists. None: nothing is remembered.</param>
    public MainViewModel(PlayerEngine engine, string? data = null)
    {
        Engine = engine;
        Library = new LibraryViewModel(data);
        Books = new ReconMediaPlayer.Core.Library.Books(data);
        ThemeChoices = ReconThemes.Families.Select(f => new ThemeChoice(f.Id, f.Label)).ToList();
        foreach (var choice in ThemeChoices) choice.Paint(ThemeMode.Auto);
        _selectedTheme = ThemeChoices[0];
        _volume = engine.Volume;
        WatchPlaylist();
        WatchDiscs();
        SetUpSound(data);
        engine.StateChanged += () => Dispatcher.UIThread.Post(OnStateChanged);
        engine.TimeChanged += () => Dispatcher.UIThread.Post(OnTimeChanged);
    }

    // A bar of no length draws its handle at the far end, so an empty one has a length of one.
    public double BarLength => DurationSeconds > 0 ? DurationSeconds : 1;

    /// <summary>
    /// Where the volume slider stands: at nothing while muted. The level itself is kept, so
    /// unmuting goes back to it, and moving the slider up unmutes.
    /// </summary>
    public double ShownVolume
    {
        get => Muted ? 0 : Volume;
        set
        {
            if (Muted && value <= 0) return;
            Volume = value;
            Muted = false;
        }
    }

    public IReadOnlyList<ThemeChoice> ThemeChoices { get; }

    public IReadOnlyList<string> LookChoices { get; } = Enum.GetValues<Look>().Select(look => look.Label()).ToList();

    // Sapphire is offered as Crystal's blue version, not as a look of its own.
    private static readonly Look[] Listed = Enum.GetValues<Look>().Where(look => look != Look.Sapphire).ToArray();
    private bool _blue;

    public IReadOnlyList<string> ShownLooks { get; } = Listed.Select(look => look.Label()).ToList();

    public int ShownLookIndex
    {
        get => Array.IndexOf(Listed, LookIndex == (int)Look.Sapphire ? Look.Crystal : (Look)LookIndex);
        set
        {
            if (value < 0 || value >= Listed.Length) return;
            LookIndex = (int)(Listed[value] == Look.Crystal && _blue ? Look.Sapphire : Listed[value]);
        }
    }

    public bool CanBeBlue => (Look)LookIndex is Look.Crystal or Look.Sapphire;

    public bool BlueVersion
    {
        get => LookIndex == (int)Look.Sapphire;
        set
        {
            if (!CanBeBlue) return;
            _blue = value;
            LookIndex = (int)(value ? Look.Sapphire : Look.Crystal);
        }
    }

    partial void OnLookIndexChanged(int value)
    {
        if ((Look)value is Look.Crystal or Look.Sapphire) _blue = value == (int)Look.Sapphire;
        OnPropertyChanged(nameof(ShownLookIndex));
        OnPropertyChanged(nameof(CanBeBlue));
        OnPropertyChanged(nameof(BlueVersion));
    }

    [ObservableProperty] private IReadOnlyList<string> _layoutChoices = Enum.GetNames<PlayerLayout>().Select(Words.T).ToList();

    [ObservableProperty] private int _layoutIndex;

    /// <summary>Play, pause and stop in blue, orange and purple.</summary>
    [ObservableProperty] private bool _colourSafe;

    public IReadOnlyList<double> Speeds { get; } = [0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0, 2.5, 3.0];

    [ObservableProperty] private IReadOnlyList<string> _repeatChoices = Said("Repeat off", "Repeat all", "Repeat one");

    [ObservableProperty] private IReadOnlyList<string> _subtitleSizes = Said("Small", "Normal", "Large", "Very large");

    [ObservableProperty] private IReadOnlyList<string> _subtitleColours = Said("White", "Yellow", "Cyan", "Green");

    private static List<string> Said(params string[] english) => english.Select(Words.T).ToList();

    private static readonly int[] Scales = [75, 100, 150, 200];
    private static readonly int[] Colours = [0xFFFFFF, 0xFFFF00, 0x00FFFF, 0x00FF00];

    [ObservableProperty] private string _title = Nothing;
    [ObservableProperty] private string _details = "";
    [ObservableProperty] private Bitmap? _cover;
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private string _question = "";
    [ObservableProperty] private double _positionSeconds;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarLength))]
    private double _durationSeconds;
    [ObservableProperty] private string _timeText = "0:00 / 0:00";
    [ObservableProperty] private string _positionText = "0:00";
    [ObservableProperty] private string _durationText = "0:00";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownVolume))]
    private double _volume;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownVolume))]
    private bool _muted;
    [ObservableProperty] private double _speed = 1.0;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _hasPicture;
    [ObservableProperty] private bool _showQueue = true;
    [ObservableProperty] private bool _shuffle;
    [ObservableProperty] private int _repeatIndex;
    [ObservableProperty] private IReadOnlyList<TrackInfo> _soundTracks = [];
    [ObservableProperty] private TrackInfo? _selectedSound;
    [ObservableProperty] private IReadOnlyList<TrackInfo> _subtitleTracks = [];
    [ObservableProperty] private TrackInfo? _selectedSubtitle;
    [ObservableProperty] private int _subtitleSizeIndex = 1;
    [ObservableProperty] private int _subtitleColourIndex;
    [ObservableProperty] private ThemeChoice _selectedTheme;

    /// <summary>Auto, Light, Dark, in the order of <see cref="ThemeMode"/>.</summary>
    [ObservableProperty] private IReadOnlyList<string> _themeModes = Said("Auto", "Light", "Dark");

    [ObservableProperty] private int _themeModeIndex;

    public ThemeMode Mode => (ThemeMode)Math.Max(0, ThemeModeIndex);

    partial void OnThemeModeIndexChanged(int value)
    {
        if (value < 0) return;
        foreach (var choice in ThemeChoices) choice.Paint((ThemeMode)value);
    }
    [ObservableProperty] private int _lookIndex;

    /// <summary>
    /// Replaces the queue with the given files, folders or playlist, and plays it. Subtitle files
    /// go with what is opened beside them, or on their own with what is already playing.
    /// </summary>
    public void Open(IEnumerable<string> paths)
    {
        var all = paths.ToList();
        var subtitles = all.Where(SubtitleFiles.IsSubtitle).ToList();
        if (subtitles.Count > 0 && subtitles.Count == all.Count)
        {
            AddSubtitles(subtitles);
            return;
        }
        var source = QueueSources.Load(all.Except(subtitles));
        if (source.Items.Count == 0)
        {
            Message = WhyNothing(source);
            return;
        }
        Replacing(() =>
        {
            Queue.Replace(source.Items, source.Style);
            Playlist.Hold(source.Items, source.Playlist);
            _failures = 0;
            _droppedSubtitles = subtitles;
            _asking.Clear();
            Ask(source.Items);
            if (Question.Length > 0) Wait();
            else if (BookLeftAt() is { } left)
            {
                Queue.Select(left);
                PlayItem(left, resume: true);
            }
            else PlayItem(Queue.Next(), resume: true);
        });
    }

    /// <summary>The box for pasting a web address, and what the person typed in it.</summary>
    [ObservableProperty] private bool _showAddress;
    [ObservableProperty] private string _addressText = "";
    [ObservableProperty] private string _addressProblem = "";

    [RelayCommand]
    private void ShowAddressBox()
    {
        AddressText = "";
        AddressProblem = "";
        ShowAddress = true;
    }

    [RelayCommand]
    private void CancelAddress() => ShowAddress = false;

    /// <summary>
    /// Plays what the person pasted, in place of the queue. This is the only way the app reaches a
    /// web address: nothing in a playlist or a saved queue does it by itself.
    /// </summary>
    [RelayCommand]
    public void OpenAddress()
    {
        if (!WebAddress.TryParse(AddressText, out var address, out var why))
        {
            AddressProblem = Words.T(why);
            return;
        }
        ShowAddress = false;
        Replacing(() =>
        {
            Queue.Replace([new QueueItem(address, WebAddress.TitleOf(address))], null);
            Playlist.Hold(Queue.Items);
            _failures = 0;
            _droppedSubtitles = [];
            _asking.Clear();
            Ask([]);
            PlayItem(Queue.Next());
        });
    }

    /// <summary>Puts them at the end of the queue. An empty queue starts playing.</summary>
    public void Add(IEnumerable<string> paths)
    {
        var all = paths.ToList();
        if (_afterReplace is not null)
        {
            _afterReplace.Add(() => Add(all));
            return;
        }
        var subtitles = all.Where(SubtitleFiles.IsSubtitle).ToList();
        if (subtitles.Count > 0 && subtitles.Count == all.Count)
        {
            AddSubtitles(subtitles);
            return;
        }
        var source = QueueSources.Load(all.Except(subtitles));
        if (source.Items.Count == 0)
        {
            Message = WhyNothing(source);
            return;
        }
        var wasEmpty = Queue.Items.Count == 0;
        Queue.Add(source.Items);
        Ask(source.Items);
        if (!wasEmpty) return;
        Queue.Style = source.Style;
        // A playlist file added to an empty queue is that playlist, opened.
        if (source.OneList) Playlist.Hold(source.Items, source.Playlist);
        _droppedSubtitles = subtitles;
        if (Question.Length == 0) PlayItem(Queue.Next(), resume: true);
        else Wait();
    }

    /// <summary>One question for all the entries that are on other computers.</summary>
    private void Ask(IEnumerable<QueueItem> added)
    {
        _asking.AddRange(added.Where(i => i.Computer is not null));
        var computers = _asking.Select(i => i.Computer!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Question = computers.Count == 0 ? "" : Words.F("This playlist uses files on {0}. Open them?", string.Join(", ", computers));
    }

    private void Wait()
    {
        Engine.Stop();
        Show(null);
        Message = "";
        _waiting = true;
    }

    [RelayCommand]
    private void OpenThem()
    {
        foreach (var item in _asking) item.Allow();
        Answered();
    }

    [RelayCommand]
    private void LeaveThem() => Answered();

    private void Answered()
    {
        _asking.Clear();
        Question = "";
        if (!_waiting) return;
        _failures = 0;
        PlayItem(Queue.Next(), resume: true);
    }

    public void AddSubtitles(IEnumerable<string> paths)
    {
        if (Engine.State is not (PlayerState.Playing or PlayerState.Paused or PlayerState.Opening))
        {
            Message = Words.T("Play a video first, then add its subtitles.");
            return;
        }
        foreach (var path in paths)
        {
            // A sound file has no picture for the engine to draw on: the player shows the lines.
            if (Engine.Path is { } playing && MediaFiles.IsSound(playing) && Transcript.Reads(path))
            {
                if (Transcript.Load(path) is not { } words) continue;
                (_transcript, _transcriptFor, _transcriptHidden) = (words, _shown, false);
                Speak();
            }
            else Engine.AddSubtitleFile(path);
        }
    }

    /// <summary>Reads the tracks of what is playing, when the person asks to see them.</summary>
    public void RefreshTracks()
    {
        _fillingTracks = true;
        SoundTracks = Engine.SoundTracks;
        SelectedSound = SoundTracks.FirstOrDefault(t => t.Id == Engine.SoundTrack);
        SubtitleTracks = Engine.SubtitleTracks.Count == 0
            ? []
            : [new TrackInfo(-1, Words.T("Off")), .. Engine.SubtitleTracks];
        SelectedSubtitle = SubtitleTracks.FirstOrDefault(t => t.Id == Engine.SubtitleTrack);
        _fillingTracks = false;
    }

    partial void OnSelectedSoundChanged(TrackInfo? value)
    {
        if (!_fillingTracks && value is not null) Engine.SoundTrack = value.Id;
    }

    partial void OnSelectedSubtitleChanged(TrackInfo? value)
    {
        if (!_fillingTracks && value is not null) Engine.SubtitleTrack = value.Id;
    }

    /// <summary>Decode video on the graphics card. Off unless the person turns it on.</summary>
    [ObservableProperty] private bool _hardwareDecoding;

    partial void OnHardwareDecodingChanged(bool value) => Engine.HardwareDecoding = value;

    partial void OnSubtitleSizeIndexChanged(int value) => ApplySubtitleStyle();

    partial void OnSubtitleColourIndexChanged(int value) => ApplySubtitleStyle();

    private void ApplySubtitleStyle()
    {
        OnPropertyChanged(nameof(SpokenSize));
        if (SubtitleSizeIndex < 0 || SubtitleColourIndex < 0) return;
        Engine.SubtitleStyle = new SubtitleStyle(Scales[SubtitleSizeIndex], Colours[SubtitleColourIndex]);
    }

    /// <summary>Notes what should come back next time.</summary>
    public void Keep(Settings settings)
    {
        settings.Volume = Volume;
        settings.Muted = Muted;
        settings.Shuffle = Shuffle;
        settings.Repeat = RepeatIndex;
        settings.ShowQueue = ShowQueue;
        settings.HardwareDecoding = HardwareDecoding;
        settings.Language = LanguageSetting;
        settings.SubtitleSize = SubtitleSizeIndex;
        settings.SubtitleColour = SubtitleColourIndex;
        settings.CheckUpdates = CheckUpdates;
        var family = ReconThemes.Families.FirstOrDefault(f => f.Id == SelectedTheme?.Id) ?? ReconThemes.Families[0];
        settings.Theme = family.For(Mode != ThemeMode.Light);
        settings.ThemeMode = Mode.ToString().ToLowerInvariant();
        settings.Look = ((Look)Math.Max(0, LookIndex)).ToString();
        settings.Typeface = Typeface.Id;
        settings.Layout = ((PlayerLayout)Math.Max(0, LayoutIndex)).ToString();

        var resuming = _resume is not null && _resume == Queue.Current;
        var active = Engine.State is PlayerState.Playing or PlayerState.Paused or PlayerState.Opening;
        var position = resuming ? TimeSpan.FromSeconds(PositionSeconds) : active ? Engine.Position : TimeSpan.Zero;
        var duration = resuming || !active ? TimeSpan.FromSeconds(DurationSeconds) : Engine.Duration;
        settings.Queue = SavedQueue.From(Queue, position, duration);
        settings.PlaylistPath = Playlist.Path;
        settings.PlaylistStamp = Playlist.Stamp;
        settings.PlaylistHeld = Playlist.Held.ToList();
        settings.OutputDevice = OutputDevice;
        settings.Skin = SkinChoice;
        KeepSound(settings);
        settings.VisualiserStyle = VisualStyleIndex;
        settings.CalmVisuals = _calmChosen;
        settings.ColourSafe = ColourSafe;
        settings.VisualsOnStage = VisualsOnStage;
        settings.RememberRecent = RememberRecent;
        settings.AppLink = AppLinkOn;
        settings.Recent = Library.Recent.ToList();
        // Where it is this moment, which the last report of the time may be behind.
        if (!resuming && Engine.State is PlayerState.Playing or PlayerState.Paused) KeepPlace(Engine.Position);
        Books.Save();
    }

    /// <summary>
    /// Brings the last run back, without playing: the queue is there and Play carries on from
    /// the same second.
    /// </summary>
    /// <param name="queue">False when the app was started to open something else.</param>
    public void Restore(Settings settings, bool queue)
    {
        Volume = Math.Clamp(settings.Volume, 0, 100);
        Muted = settings.Muted;
        RepeatIndex = Math.Clamp(settings.Repeat, 0, RepeatChoices.Count - 1);
        ShowQueue = settings.ShowQueue;
        LayoutIndex = Enum.TryParse<PlayerLayout>(settings.Layout, out var layout) && Enum.IsDefined(layout) ? (int)layout : 0;
        HardwareDecoding = settings.HardwareDecoding;
        LanguageSetting = settings.Language is Words.Auto || Words.Languages.Any(l => l.Code == settings.Language) ? settings.Language : Words.Auto;
        OnLanguageSettingChanged(LanguageSetting); // also when it is "auto" and was before: the computer's language still has to be taken
        SubtitleSizeIndex = Math.Clamp(settings.SubtitleSize, 0, SubtitleSizes.Count - 1);
        SubtitleColourIndex = Math.Clamp(settings.SubtitleColour, 0, SubtitleColours.Count - 1);
        Shuffle = settings.Shuffle;
        CheckUpdates = settings.CheckUpdates;
        var (colours, mode) = ReconThemes.Saved(settings.Theme, settings.ThemeMode);
        SelectedTheme = ThemeChoices.First(c => c.Id == colours.Id);
        ThemeModeIndex = (int)mode;
        LookIndex = Enum.TryParse<Look>(settings.Look, out var look) && Enum.IsDefined(look) ? (int)look : 0;
        TypefaceIndex = Math.Max(0, Typefaces.All.ToList().FindIndex(t => t.Id == settings.Typeface));

        RememberRecent = settings.RememberRecent;
        AppLinkOn = settings.AppLink;
        OutputDevice = settings.OutputDevice ?? "";
        SkinChoice = settings.Skin ?? "";
        RestoreSound(settings);
        VisualsOnStage = settings.VisualsOnStage;
        ColourSafe = settings.ColourSafe;
        RestoreVisuals(settings.VisualiserStyle, settings.CalmVisuals,
            OperatingSystem.IsWindows() && !Views.WindowShape.Animations());
        Library.Recent = RememberRecent
            ? (settings.Recent ?? []).Where(e => !string.IsNullOrEmpty(e?.Path) && e.Title is not null).Take(ReconMediaPlayer.Core.Library.Recent.Most).ToList()
            : [];

        // A theme that was taken out is said once: what is saved from now on is the one that replaced it.
        if (ReconThemes.RemovedName(settings.Theme) is { } gone)
            Message = Words.F("{0} is now {1}. You can change it under Theme.", gone, SelectedTheme.Label);

        if (!queue || settings.Queue is not { Items: not null } saved) return;
        saved.RestoreTo(Queue);
        // Settings from before 1.4.1 didn't say: what comes back is taken as needing no saving.
        if (settings.PlaylistHeld is null) Playlist.Hold(Queue.Items);
        else Playlist.Restore(settings.PlaylistPath, settings.PlaylistStamp, settings.PlaylistHeld);
        if (Queue.Current is not { } current) return;

        Show(current);
        var duration = Seconds(saved.Duration);
        var position = Seconds(saved.Position);
        // Stopped right at the end: start that one again.
        if (position > duration - TimeSpan.FromSeconds(2)) position = TimeSpan.Zero;
        _resume = current;
        SetTime(position, duration);
        // A file on another computer isn't looked at until Play is pressed.
        if (current.Problem == QueueProblem.None && !current.Path.StartsWith(@"\") && !current.Path.StartsWith("//"))
            ReadTags(current);

        static TimeSpan Seconds(double value) => TimeSpan.FromSeconds(value is > 0 and < 10_000_000 ? value : 0);
    }

    public void PlayChosen(QueueItem item)
    {
        Queue.Select(item);
        _failures = 0;
        PlayItem(Queue.Current, resume: true);
    }

    public void Remove(IReadOnlyCollection<QueueItem> items)
    {
        var wasActive = Engine.State is PlayerState.Playing or PlayerState.Opening or PlayerState.Paused;
        var currentGoes = Queue.Remove(items);
        // Emptied by the person: nothing of the old playlist file stays with it.
        if (Queue.Items.Count == 0) Playlist.Hold([]);
        _asking.RemoveAll(items.Contains);
        Ask([]);
        if (!currentGoes) return;

        // The one playing was taken out.
        if (Queue.Current is not null && wasActive) PlayItem(Queue.Current);
        else
        {
            Engine.Stop();
            Show(Queue.Current);
        }
    }

    [RelayCommand]
    private void ClearQueue() => Remove([.. Queue.Items]);

    /// <summary>Writes the queue to a playlist file. False, with the reason shown, if it couldn't.</summary>
    public bool Save(string path)
    {
        // Only ever a playlist: a sound or a video of the person's must never be written over.
        if (!M3u.IsPlaylist(path))
        {
            Message = Words.T("Save the playlist under a name ending in .m3u8, .m3u, .pls, .xspf or .wpl.");
            return false;
        }
        try
        {
            var kept = Kept.ToList();
            M3u.Write(path, kept, Queue.Style);
            Playlist.Hold(kept, path);
            Message = "";
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message = Words.F("Couldn't save the playlist: {0}", e.Message);
            return false;
        }
    }

    /// <summary>
    /// Saves the playlist where it came from, without asking. <see cref="SaveResult.NeedsName"/>
    /// when it has never been a file; <see cref="SaveResult.Failed"/>, with the reason in
    /// <see cref="Message"/>, when writing it would not be safe or didn't work.
    /// </summary>
    public SaveResult SaveByItself()
    {
        if (!HasUnsavedPlaylist) return SaveResult.Saved;
        if (Playlist.Path is not { } path) return SaveResult.NeedsName;
        if (Playlist.ChangedOutside)
        {
            Message = Words.F("{0} was changed or removed outside this app, so it wasn't written over.", Path.GetFileName(path));
            return SaveResult.Failed;
        }
        return Save(path) ? SaveResult.Saved : SaveResult.Failed;
    }

    [RelayCommand]
    private void PlayPause()
    {
        if (Engine.State == PlayerState.Playing) Engine.Pause();
        else if (Engine.State == PlayerState.Paused) Engine.Play();
        else if (Queue.Current is not null) PlayItem(Queue.Current, resume: true);
        else PlayItem(Queue.Next(), resume: true);
    }

    [RelayCommand]
    private void Stop()
    {
        Engine.Stop();
        if (_resume is null) return;
        _resume = null;
        SetTime(TimeSpan.Zero, TimeSpan.FromSeconds(DurationSeconds));
    }

    [RelayCommand]
    private void Next()
    {
        if (NextChapter()) return;
        _failures = 0;
        PlayItem(Queue.Next());
    }

    [RelayCommand]
    private void Previous()
    {
        if (PreviousChapter()) return;
        // As players usually do: go to the start first, then to the file before.
        _failures = 0;
        if (Engine.Position <= TimeSpan.FromSeconds(3) && Queue.Previous() is { } before) PlayItem(before);
        else Engine.Seek(TimeSpan.Zero);
    }

    partial void OnPositionSecondsChanged(double value)
    {
        if (_fromEngine) return;
        _sleepAt = null;
        // Moved before Play was pressed: that is where Play will start.
        if (_resume is not null) ShowTime(TimeSpan.FromSeconds(value), TimeSpan.FromSeconds(DurationSeconds));
        else Engine.Seek(TimeSpan.FromSeconds(value));
    }

    partial void OnVolumeChanged(double value) => Engine.Volume = (int)Math.Round(value);

    partial void OnMutedChanged(bool value) => Engine.Muted = value;

    partial void OnSpeedChanged(double value) => Engine.Speed = value;

    partial void OnShuffleChanged(bool value) => Queue.Shuffle = value;

    partial void OnRepeatIndexChanged(int value)
    {
        Queue.Repeat = (RepeatMode)Math.Max(0, value);
        OnPropertyChanged(nameof(IsRepeating));
        OnPropertyChanged(nameof(IsRepeatingOne));
        OnPropertyChanged(nameof(RepeatName));
    }

    public bool IsRepeating => RepeatIndex > 0;

    public bool IsRepeatingOne => RepeatIndex == (int)RepeatMode.One;

    public string RepeatName => RepeatChoices[Math.Max(0, RepeatIndex)];

    public void ChangeRepeat() => RepeatIndex = (RepeatIndex + 1) % RepeatChoices.Count;

    /// <param name="resume">The person chose it: a long file carries on where it was left.</param>
    private void PlayItem(QueueItem? item, bool resume = false, TimeSpan? from = null)
    {
        if (item is null) return;
        var remembered = TimeSpan.Zero;
        if (from is null && item == _resume) from = TimeSpan.FromSeconds(PositionSeconds);
        else if (from is null && resume && item.Problem == QueueProblem.None) from = remembered = PlaceFor(item);
        var start = from ?? TimeSpan.Zero;
        // Playing again after Stop: it stays on screen, so keep what is known about it.
        var again = item == _shown;
        _resume = null;
        _waiting = false;
        if (!again) Show(item);
        _engineChapters = null;
        Message = "";
        HasPicture = false;
        _over = false;
        SetTime(start, TimeSpan.Zero);
        BookNote = remembered > TimeSpan.Zero ? Words.F("Carrying on from {0}", Clock(remembered)) : "";

        if (item.Problem == QueueProblem.None)
        {
            ApplySound(item);
            Engine.Open(item.Path, _droppedSubtitles, start);
            ReadTranscript(item, _droppedSubtitles);
            _droppedSubtitles = [];
            ReadTags(item, played: true);
            return;
        }
        Engine.Stop();
        _over = true;
        MoveOn(item.Problem switch
        {
            QueueProblem.WebAddress => Words.F("{0} is a web address in a playlist, which isn't opened. To play it, use File, Open web address.", item.Title),
            QueueProblem.OtherComputer => Words.F("{0} is on another computer, so it wasn't opened.", item.Title),
            _ => Words.F("{0} is a playlist inside a playlist, which isn't played.", item.Title)
        });
    }

    private void Show(QueueItem? item)
    {
        if (item != _shown)
        {
            LeaveBook();
            ForgetTranscript();
        }
        _shown = item;
        Title = item?.Title ?? Nothing;
        Details = "";
        Cover = null;
        RefreshBook();
    }

    // Away from the window's thread: a file on a slow disk mustn't freeze it.
    private async void ReadTags(QueueItem item, bool played = false)
    {
        if (WebAddress.Is(item.Path)) return; // nothing to read without fetching it
        if (IsDiscTrack(item.Path))
        {
            // The names come from the disc, when it is the one in the drive.
            if (Discs.DetailsOf(item.Path) is not { } disc) return;
            item.Details = disc;
            if (_shown == item) ShowDisc(disc);
            return;
        }
        var (tags, cover, chapters) = await Task.Run(() =>
        {
            var read = MediaTags.Read(item.Path);
            return (read, CoverArt.Decode(read.Cover), SheetChapters(item));
        });
        Note(item, tags);
        if (played) Remember(item, tags);
        if (_shown != item) return; // something else is playing by now
        Title = tags.Title ?? item.Title;
        Details = string.Join(" — ", new[] { tags.Artist, tags.Album }.OfType<string>());
        Cover = cover;
        _sheetChapters = chapters;
        RefreshBook();
    }

    /// <summary>Skips a file that can't play, but never goes round a queue of them for ever.</summary>
    private void MoveOn(string why)
    {
        if (++_failures < Queue.Items.Count && Queue.Next() is { } next)
        {
            // Posted, so a long run of bad entries doesn't nest.
            Dispatcher.UIThread.Post(() =>
            {
                if (Queue.Current != next) return;
                PlayItem(next);
                if (Message.Length == 0) Message = why;
            });
        }
        Message = why;
    }

    private void OnStateChanged()
    {
        IsPlaying = Engine.State == PlayerState.Playing;
        SoundToDraw = Engine.State is PlayerState.Playing or PlayerState.Paused && Engine.Path is { } now
            && MediaFiles.IsSound(now) && !WebAddress.Is(now) && !IsDiscTrack(now);
        // The sleep timer turns the sound down: playing again, or pausing after it, brings it back.
        if (Engine.State is PlayerState.Paused or PlayerState.Playing && SleepIndex == 0) Engine.Fade = 1;
        switch (Engine.State)
        {
            // A broken file can "end" like a good one, without ever having had a length.
            case PlayerState.Ended when !_over && Engine.HasLength:
                _over = true;
                _failures = 0;
                if (RememberRecent && Engine.Path is { } finished) Library.CountPlay(finished);
                if (NotedPath is { } done) Books.Leave(done, Engine.Duration, Engine.Duration);
                if (!SleepsAtEnd()) PlayItem(Queue.Next(finished: true));
                break;
            case PlayerState.Ended or PlayerState.Failed when !_over:
                _over = true;
                MoveOn(Words.F("Can't play {0}.", Engine.Path is { } failed && (WebAddress.Is(failed) || IsDiscTrack(failed))
                    ? _shown?.ShownTitle : Path.GetFileName(Engine.Path)));
                break;
            case PlayerState.Stopped:
                HasPicture = false;
                SetTime(TimeSpan.Zero, Engine.Duration);
                break;
        }
    }

    private void OnTimeChanged()
    {
        if (Engine.State is not (PlayerState.Playing or PlayerState.Paused)) return;
        if (Engine.Position > TimeSpan.Zero) _failures = 0;
        SetTime(Engine.Position, Engine.Duration);
        FollowBook();
        Speak();
    }

    private void SetTime(TimeSpan position, TimeSpan duration)
    {
        _fromEngine = true;
        DurationSeconds = duration.TotalSeconds;
        PositionSeconds = position.TotalSeconds;
        _fromEngine = false;
        ShowTime(position, duration);
        if (duration > TimeSpan.Zero) NoteLength(duration);
    }

    private void ShowTime(TimeSpan position, TimeSpan duration)
    {
        PositionText = Clock(position);
        DurationText = Clock(duration);
        TimeText = $"{PositionText} / {DurationText}";
    }

    private static string WhyNothing(QueueSource source) => source.Unreadable.Count > 0
        ? Words.F("Couldn't read {0}.", Path.GetFileName(source.Unreadable[0]))
        : Words.T("Nothing there that can be played.");

    internal static string Clock(TimeSpan time) =>
        time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
}
