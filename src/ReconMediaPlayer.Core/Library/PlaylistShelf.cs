using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.Core.Library;

public sealed record SavedPlaylist(string Name, string Path);

/// <summary>
/// The person's own playlists, apart from the play queue: ordinary .m3u8 files in one folder.
/// Each method that changes something throws <see cref="IOException"/> or
/// <see cref="UnauthorizedAccessException"/> when it can't.
/// </summary>
public sealed class PlaylistShelf(string folder)
{
    public string Folder { get; } = folder;

    public List<SavedPlaylist> All() => !Directory.Exists(Folder)
        ? []
        : Directory.EnumerateFiles(Folder)
            .Where(M3u.IsPlaylist)
            .Select(p => new SavedPlaylist(Path.GetFileNameWithoutExtension(p), p))
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>A name that can be a file's name, or null.</summary>
    public static string? Clean(string name)
    {
        var bad = Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '/', '\\', '|', '?', '*']).ToHashSet();
        var clean = new string(name.Where(c => !bad.Contains(c) && !char.IsControl(c)).ToArray()).Trim().TrimEnd('.');
        return clean.Length is 0 or > 100 ? null : clean;
    }

    public bool Has(string name) => All().Any(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase));

    /// <summary>Makes a new one. Never writes over one that is there.</summary>
    public SavedPlaylist Create(string name, IEnumerable<QueueItem> items, M3uStyle? style = null)
    {
        if (Clean(name) is not { } clean || Has(clean)) throw new IOException("That name can't be used.");
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, clean + ".m3u8");
        M3u.Write(path, items, style);
        return new SavedPlaylist(clean, path);
    }

    public SavedPlaylist Rename(SavedPlaylist list, string name)
    {
        if (Clean(name) is not { } clean) throw new IOException("That name can't be used.");
        // The same name in other capitals is this list, not another one in the way.
        if (!string.Equals(clean, list.Name, StringComparison.CurrentCultureIgnoreCase) && Has(clean))
            throw new IOException("That name is taken.");
        var path = Path.Combine(Folder, clean + Path.GetExtension(list.Path));
        File.Move(list.Path, path);
        return new SavedPlaylist(clean, path);
    }

    public void Delete(SavedPlaylist list) => File.Delete(list.Path);

    public void Add(SavedPlaylist list, IEnumerable<QueueItem> items)
    {
        var read = M3u.Read(list.Path);
        M3u.Write(list.Path, read.Items.Concat(items), read.Style);
    }

    /// <summary>A copy of a playlist from anywhere, under its own name or the next free one.</summary>
    public SavedPlaylist Import(string file)
    {
        var read = M3u.Read(file);
        var name = Clean(Path.GetFileNameWithoutExtension(file)) ?? "playlist";
        var free = name;
        for (var n = 2; Has(free); n++) free = $"{name} {n}";
        return Create(free, read.Items, read.Style);
    }

    public static void Export(SavedPlaylist list, string file)
    {
        if (!M3u.IsPlaylist(file)) throw new IOException("A playlist's name ends in .m3u8, .m3u, .pls, .xspf or .wpl.");
        var read = M3u.Read(list.Path);
        M3u.Write(file, read.Items, read.Style);
    }
}
