using System.Text.Json;

namespace ReconMediaPlayer.Core.Discs;

public sealed class SeenTrack
{
    public int Number { get; set; }
    public string? Title { get; set; }
    public string? Artist { get; set; }
    public double Seconds { get; set; }
}

/// <summary>A disc that has been in a drive, with the names seen on it.</summary>
public sealed class SeenDisc
{
    public string Id { get; set; } = "";
    public string? Title { get; set; }
    public string? Artist { get; set; }
    public DateTime Seen { get; set; }
    public List<SeenTrack> Tracks { get; set; } = [];
}

/// <summary>The discs seen lately, kept in discs.json in the app's folder, newest first.</summary>
public sealed class DiscShelf
{
    private const int Most = 100;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string? _file;
    private List<SeenDisc> _discs = [];

    /// <param name="folder">The app's folder. None: nothing outlasts the run.</param>
    public DiscShelf(string? folder)
    {
        if (folder is null) return;
        _file = Path.Combine(folder, "discs.json");
        try
        {
            if (!File.Exists(_file)) return;
            _discs = JsonSerializer.Deserialize<List<SeenDisc>>(File.ReadAllText(_file), Options)?
                .Where(d => d is { Id.Length: > 0, Tracks: not null }).Take(Most).ToList() ?? [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Only history: a damaged file is started again.
        }
    }

    public IReadOnlyList<SeenDisc> All => _discs;

    public SeenDisc? Find(string id) => _discs.FirstOrDefault(d => d.Id == id);

    public void Keep(SeenDisc disc)
    {
        _discs = [disc, .. _discs.Where(d => d.Id != disc.Id).Take(Most - 1)];
        Save();
    }

    public void Clear()
    {
        _discs = [];
        Save();
    }

    private void Save()
    {
        if (_file is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var writing = _file + ".new";
            File.WriteAllText(writing, JsonSerializer.Serialize(_discs, Options));
            File.Move(writing, _file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Only history.
        }
    }
}
