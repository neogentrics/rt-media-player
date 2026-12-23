using System.Text.Json;

namespace ReconMediaPlayer.Core.Library;

/// <summary>One file the library knows, with what it said about itself when last read.</summary>
public sealed record LibraryItem
{
    public required string Path { get; init; }

    /// <summary>The library folder it was found under.</summary>
    public required string Folder { get; init; }

    public required string Title { get; init; }
    public string? Artist { get; init; }
    public string? AlbumArtist { get; init; }
    public string? Album { get; init; }
    public string? Genre { get; init; }
    public int Year { get; init; }
    public int Track { get; init; }
    public int Disc { get; init; }
    public double Seconds { get; init; }
    public bool IsVideo { get; init; }

    // To know a file that hasn't changed, so it isn't read again.
    public long Size { get; init; }
    public long Modified { get; init; }

    public DateTime Added { get; init; }
}

/// <summary>
/// The folders the person added and what is in them. Kept in one file on this computer;
/// nothing about it leaves.
/// </summary>
public sealed class MediaLibrary
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public List<string> Folders { get; set; } = [];

    public List<LibraryItem> Items { get; set; } = [];

    /// <summary>A missing or damaged file gives an empty library: a new scan fills it again.</summary>
    public static MediaLibrary Load(string file)
    {
        try
        {
            var read = JsonSerializer.Deserialize<MediaLibrary>(File.ReadAllText(file), Options) ?? new MediaLibrary();
            read.Folders = (read.Folders ?? []).Where(f => !string.IsNullOrWhiteSpace(f)).ToList();
            read.Items = (read.Items ?? []).Where(i => !string.IsNullOrEmpty(i?.Path) && i.Title is not null).ToList();
            return read;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new MediaLibrary();
        }
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        // Written beside it first, so a failure leaves the old one.
        var temporary = file + ".saving";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, Options));
            File.Move(temporary, file, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public bool AddFolder(string folder)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (Folders.Contains(folder, PathComparer)) return false;
        Folders.Add(folder);
        return true;
    }

    /// <summary>Forgets the folder and what was found in it. The files themselves stay.</summary>
    public void RemoveFolder(string folder)
    {
        Folders.RemoveAll(f => PathComparer.Equals(f, folder));
        Items.RemoveAll(i => PathComparer.Equals(i.Folder, folder));
    }

    /// <summary>Added folders that can't be reached just now. What was in them is kept.</summary>
    public List<string> MissingFolders() => Folders.Where(f => !Directory.Exists(f)).ToList();

    public static StringComparer PathComparer =>
        OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
}
