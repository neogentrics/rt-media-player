using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;
using ReconMediaPlayer.Core.Sound;

namespace ReconMediaPlayer.App.ViewModels;

/// <summary>One slider of the equaliser.</summary>
public sealed partial class BandViewModel(string name, double lowest, double highest, Action changed) : ObservableObject
{
    [ObservableProperty] private string _name = name;
    public double Lowest { get; } = lowest;
    public double Highest { get; } = highest;

    [ObservableProperty] private double _value;

    public void Rename(string said) => Name = said;

    public string Shown => Value == 0 ? "0" : Value.ToString("+0;-0;0");

    partial void OnValueChanged(double value)
    {
        OnPropertyChanged(nameof(Shown));
        changed();
    }
}

// The equaliser, even volume and measuring loudness.
public partial class MainViewModel
{
    private SoundShelf _sounds = new(null);
    private EqualiserChoice _forEverything = new();
    private IReadOnlyList<EqualiserPreset> _presets = [];
    private string? _soundPath;
    private bool _filling;
    private CancellationTokenSource? _measuring;

    [ObservableProperty] private bool _equaliserOn;
    [ObservableProperty] private bool _thisFileOnly;
    [ObservableProperty] private bool _canChooseForFile;
    [ObservableProperty] private int _presetIndex = -1;
    [ObservableProperty] private IReadOnlyList<string> _presetNames = [];
    [ObservableProperty] private int _evenVolumeIndex;
    [ObservableProperty] private IReadOnlyList<string> _evenVolumeChoices = Said("Leave as recorded", "Each track", "Each album");
    [ObservableProperty] private bool _isMeasuring;

    /// <summary>The preamp first, then the ten bands.</summary>
    public ObservableCollection<BandViewModel> Bands { get; } = [];

    private void SetUpSound(string? data)
    {
        _sounds = new SoundShelf(data);
        Bands.Add(new BandViewModel(Words.T("Preamp"), EqualiserChoice.MinPreamp, EqualiserChoice.MaxPreamp, OnBandMoved));
        foreach (var hertz in PlayerEngine.EqualiserFrequencies())
        {
            var name = hertz >= 1000 ? FormattableString.Invariant($"{hertz / 1000:0.#} kHz") : FormattableString.Invariant($"{hertz:0} Hz");
            Bands.Add(new BandViewModel(name, EqualiserChoice.MinBand, EqualiserChoice.MaxBand, OnBandMoved));
        }
        _presets = PlayerEngine.EqualiserPresets();
        PresetNames = _presets.Select(p => Words.T(p.Name)).ToList();
    }

    // The words change with the language; the choice stays.
    private void RenameSound()
    {
        if (Bands.Count == 0) return;
        var preset = PresetIndex;
        _filling = true;
        PresetNames = _presets.Select(p => Words.T(p.Name)).ToList();
        PresetIndex = preset;
        Bands[0].Rename(Words.T("Preamp"));
        _filling = false;
    }

    private EqualiserChoice Sliders() => new()
    {
        Preamp = (float)Bands[0].Value,
        Bands = Bands.Skip(1).Select(b => (float)b.Value).ToArray()
    };

    private void Fill(EqualiserChoice choice)
    {
        var filling = _filling;
        _filling = true;
        Bands[0].Value = choice.Preamp;
        for (var i = 0; i < EqualiserChoice.BandCount; i++) Bands[i + 1].Value = choice.Bands[i];
        _filling = filling;
    }

    // Moving a slider by hand switches the equaliser on: a slider that did nothing would mislead.
    private void OnBandMoved()
    {
        if (_filling) return;
        _filling = true;
        PresetIndex = -1;
        EqualiserOn = true;
        _filling = false;
        KeepSliders();
    }

    private void KeepSliders()
    {
        var choice = Sliders();
        if (ThisFileOnly && _soundPath is { } path) _sounds.Keep(path, choice);
        else _forEverything = choice;
        Engine.Equaliser = EqualiserOn ? choice : null;
    }

    partial void OnPresetIndexChanged(int value)
    {
        if (_filling || value < 0 || value >= _presets.Count) return;
        Fill(_presets[value].Choice);
        _filling = true;
        EqualiserOn = true;
        _filling = false;
        KeepSliders();
    }

    partial void OnEqualiserOnChanged(bool value)
    {
        if (!_filling) Engine.Equaliser = value ? Sliders() : null;
    }

    partial void OnThisFileOnlyChanged(bool value)
    {
        if (_filling || _soundPath is not { } path) return;
        if (value) _sounds.Keep(path, Sliders());
        else
        {
            _sounds.Keep(path, null);
            Fill(_forEverything);
            PresetIndex = -1;
            Engine.Equaliser = EqualiserOn ? _forEverything.Copy() : null;
        }
    }

    public void FlattenEqualiser()
    {
        Fill(new EqualiserChoice());
        PresetIndex = -1;
        KeepSliders();
    }

    private EvenVolumeMode EvenMode => (EvenVolumeMode)Math.Clamp(EvenVolumeIndex, 0, 2);

    // Before a file is opened, so it never starts at the wrong loudness or tone.
    private void ApplySound(QueueItem item)
    {
        var local = !WebAddress.Is(item.Path) && !IsDiscTrack(item.Path) && item.Path != PracticePath && item.Computer is null;
        _soundPath = local ? item.Path : null;
        CanChooseForFile = local;
        var own = local ? _sounds.Equaliser(item.Path) : null;
        _filling = true;
        if (ThisFileOnly || own is not null) PresetIndex = -1;
        ThisFileOnly = own is not null;
        Fill(own ?? _forEverything);
        _filling = false;
        Engine.Equaliser = EqualiserOn ? Sliders() : null;
        ApplyLevel();
    }

    private void ApplyLevel()
    {
        // The tags are read here and now: only for a file on this computer, and only when asked for.
        Engine.Level = EvenMode != EvenVolumeMode.Off && _soundPath is { } path && File.Exists(path)
            ? EvenVolume.Gain(EvenMode, path, MediaTags.Read(path), _sounds)
            : 0;
    }

    partial void OnEvenVolumeIndexChanged(int value)
    {
        if (value >= 0) ApplyLevel();
    }

    private void KeepSound(Core.Session.Settings settings)
    {
        settings.EqualiserOn = EqualiserOn;
        settings.Equaliser = _forEverything.Copy();
        settings.EvenVolume = EvenMode.ToString().ToLowerInvariant();
        _sounds.Save();
    }

    private void RestoreSound(Core.Session.Settings settings)
    {
        _forEverything = EqualiserChoice.Sound(settings.Equaliser);
        _filling = true;
        EqualiserOn = settings.EqualiserOn;
        Fill(_forEverything);
        _filling = false;
        EvenVolumeIndex = Enum.TryParse<EvenVolumeMode>(settings.EvenVolume, true, out var mode) && Enum.IsDefined(mode) ? (int)mode : 0;
        Engine.Equaliser = EqualiserOn ? _forEverything.Copy() : null;
    }

    public void StopMeasuring() => _measuring?.Cancel();

    /// <summary>
    /// Measures the sound files in a folder and the folders inside it that have no ReplayGain
    /// tags and no measurement yet. Nothing is written to them.
    /// </summary>
    public async Task MeasureFolder(string folder)
    {
        if (IsMeasuring) return;
        IsMeasuring = true;
        using var cancel = _measuring = new CancellationTokenSource();
        var measured = 0;
        var failed = 0;
        try
        {
            Message = Words.T("Measuring loudness…");
            var files = await Task.Run(() => MediaFiles.Expand([folder])
                .Where(f => MediaFiles.IsSound(f) && _sounds.Measurement(f) is null)
                .ToList(), cancel.Token);
            var done = 0;
            using var reader = new LoudnessReader();
            await Parallel.ForEachAsync(files, new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4),
                CancellationToken = cancel.Token
            }, async (file, token) =>
            {
                var tags = MediaTags.Read(file);
                if (tags.TrackGain is null)
                {
                    if (await reader.Read(file, token) is { } result)
                    {
                        _sounds.Keep(file, result, tags.Album);
                        Interlocked.Increment(ref measured);
                    }
                    else Interlocked.Increment(ref failed);
                }
                var count = Interlocked.Increment(ref done);
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    if (IsMeasuring) Message = Words.F("Measuring loudness: {0} of {1}", count, files.Count);
                });
            });
            Message = failed == 0 ? Words.F("Loudness measured for {0} files.", measured)
                : Words.F("Loudness measured for {0} files; {1} could not be read.", measured, failed);
        }
        catch (OperationCanceledException)
        {
            Message = Words.F("Measuring stopped. {0} files were measured.", measured);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message = Words.T("That folder could not be read.");
        }
        finally
        {
            IsMeasuring = false;
            _measuring = null;
            _sounds.Save();
            ApplyLevel();
        }
    }
}
