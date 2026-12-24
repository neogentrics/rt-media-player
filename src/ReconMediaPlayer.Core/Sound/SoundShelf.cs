using System.Text.Json;

namespace ReconMediaPlayer.Core.Sound;

/// <summary>What the app keeps about one file's sound. The file itself is never written to.</summary>
public sealed class FileSound
{
    public EqualiserChoice? Equaliser { get; set; }
    public double? Loudness { get; set; }
    public double Peak { get; set; }
    public double Seconds { get; set; }
    public string? Album { get; set; }
    // The file as it was when measured; a changed one is measured again.
    public long Size { get; set; }
    public long Changed { get; set; }
}

/// <summary>Equalisers chosen for single files, and measured loudness, in sound.json.</summary>
public sealed class SoundShelf
{
    private const int Most = 20000;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private static readonly StringComparer Names =
        OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
    private readonly string? _file;
    private readonly Dictionary<string, FileSound> _files = new(Names);
    private readonly object _lock = new();

    /// <param name="folder">The app's folder. None: nothing outlasts the run.</param>
    public SoundShelf(string? folder)
    {
        if (folder is null) return;
        _file = Path.Combine(folder, "sound.json");
        try
        {
            if (!File.Exists(_file)) return;
            foreach (var (path, sound) in JsonSerializer.Deserialize<Dictionary<string, FileSound>>(File.ReadAllText(_file), Options) ?? [])
                if (sound is not null && _files.Count < Most) _files[path] = sound;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Choices that can be made again: a damaged file is started over.
        }
    }

    public EqualiserChoice? Equaliser(string path)
    {
        lock (_lock)
            return _files.GetValueOrDefault(path)?.Equaliser is { } choice ? EqualiserChoice.Sound(choice) : null;
    }

    /// <param name="choice">Null to use the setting for everything again.</param>
    public void Keep(string path, EqualiserChoice? choice)
    {
        lock (_lock)
        {
            var sound = _files.GetValueOrDefault(path);
            if (sound is null)
            {
                if (choice is null || _files.Count >= Most) return;
                _files[path] = sound = new FileSound();
            }
            sound.Equaliser = choice?.Copy();
            if (sound is { Equaliser: null, Loudness: null }) _files.Remove(path);
        }
    }

    /// <summary>The measured loudness, unless the file has changed since.</summary>
    public FileSound? Measurement(string path)
    {
        lock (_lock)
        {
            if (_files.GetValueOrDefault(path) is not { Loudness: not null } sound) return null;
            var (size, changed) = Stamp(path);
            return size == sound.Size && changed == sound.Changed ? sound : null;
        }
    }

    public void Keep(string path, Measured measured, string? album)
    {
        lock (_lock)
        {
            var sound = _files.GetValueOrDefault(path);
            if (sound is null)
            {
                if (_files.Count >= Most) return;
                _files[path] = sound = new FileSound();
            }
            (sound.Size, sound.Changed) = Stamp(path);
            sound.Loudness = measured.Loudness;
            sound.Peak = measured.Peak;
            sound.Seconds = measured.Seconds;
            sound.Album = album;
        }
    }

    /// <summary>
    /// The loudness and peak of the measured tracks in one folder under one album name, longer
    /// tracks counting for more; null when the file itself has not been measured.
    /// </summary>
    public (double Loudness, double Peak)? Album(string path)
    {
        lock (_lock)
        {
            if (Measurement(path) is not { } own) return null;
            var folder = Path.GetDirectoryName(path);
            var tracks = _files
                .Where(f => f.Value is { Loudness: not null, Seconds: > 0 } && Names.Equals(f.Value.Album, own.Album)
                    && Names.Equals(Path.GetDirectoryName(f.Key), folder))
                .Select(f => f.Value).ToList();
            if (tracks.Count == 0) return (own.Loudness!.Value, own.Peak);
            var energy = tracks.Sum(t => t.Seconds * Math.Pow(10, t.Loudness!.Value / 10)) / tracks.Sum(t => t.Seconds);
            return (10 * Math.Log10(energy), tracks.Max(t => t.Peak));
        }
    }

    public void Save()
    {
        if (_file is null) return;
        try
        {
            lock (_lock)
            {
                if (_files.Count == 0 && !File.Exists(_file)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                var writing = _file + ".new";
                File.WriteAllText(writing, JsonSerializer.Serialize(_files, Options));
                File.Move(writing, _file, overwrite: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Kept for this run only.
        }
    }

    private static (long Size, long Changed) Stamp(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? (file.Length, file.LastWriteTimeUtc.Ticks) : (0, 0);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return (0, 0);
        }
    }
}
