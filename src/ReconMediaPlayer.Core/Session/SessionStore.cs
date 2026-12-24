using System.Text.Json;

namespace ReconMediaPlayer.Core.Session;

/// <summary>Reads and writes <see cref="Settings"/> in the person's own data folder.</summary>
public sealed class SessionStore(string folder)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private string? _written;

    /// <summary>Where the settings, the library and the person's playlists are.</summary>
    public string Folder => folder;

    private string File => Path.Combine(folder, "settings.json");

    /// <summary>
    /// Apart from where the app is installed, so an update or a reinstall leaves it alone.
    /// The folder is still called ReconMediaPlayer after the rename to RT Media Player, so
    /// nobody loses their queue and settings.
    /// </summary>
    public static SessionStore Default() => new(DefaultFolder());

    /// <summary>Where <see cref="Default"/> keeps things.</summary>
    public static string DefaultFolder() =>
        Environment.GetEnvironmentVariable("RMP_DATA_DIR")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ReconMediaPlayer");

    /// <summary>True when the app has been used here before.</summary>
    public bool Exists => System.IO.File.Exists(File);

    /// <summary>A missing or damaged file gives a fresh start rather than an error.</summary>
    public Settings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File), Options) ?? new Settings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Settings();
        }
    }

    public void Save(Settings settings)
    {
        var json = JsonSerializer.Serialize(settings, Options);
        if (json == _written) return;
        try
        {
            Directory.CreateDirectory(folder);
            // Written beside the old one first, so a crash never leaves half a file.
            var temporary = File + ".saving";
            System.IO.File.WriteAllText(temporary, json);
            System.IO.File.Move(temporary, File, overwrite: true);
            _written = json;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Losing the place is not worth stopping the player for.
        }
    }
}
