using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>
/// The computer's disc drives. Every call may wait a long time on a worn disc, so none is made
/// on the window's thread.
/// </summary>
public interface IDiscDrives
{
    IReadOnlyList<string> Drives();

    /// <summary>What the drive can read. A CD drive where the system doesn't say.</summary>
    DriveKind Kind(string drive) => DriveKind.Cd;

    /// <summary>Null when there is no disc. It changes when the disc does, and is cheap to ask.</summary>
    string? Signature(string drive);

    /// <summary>Null when the drive is empty or its disc is not an Audio CD.</summary>
    Disc? Read(string drive);

    /// <summary>What a disc that isn't an Audio CD is. Null when it can't be read.</summary>
    DiscContents? Contents(string drive) => null;

    bool Eject(string drive);
}

public static class DiscDrives
{
    public static IDiscDrives ForThisComputer()
    {
        // For developing without a drive: a folder of made-up "volumes", read as a Mac reads its discs.
        if (Environment.GetEnvironmentVariable("RMP_DISC_VOLUMES") is { Length: > 0 } volumes) return new MacDiscDrives(volumes);
        if (OperatingSystem.IsWindows()) return new WindowsDiscDrives();
        if (OperatingSystem.IsLinux()) return new LinuxDiscDrives();
        if (OperatingSystem.IsMacOS()) return new MacDiscDrives();
        return new NoDiscDrives();
    }

    /// <summary>A disc's kind and name, from the folder its files are in.</summary>
    public static DiscContents? ContentsOf(string? root, string? name)
    {
        if (root is null) return null;
        try
        {
            if (!Directory.Exists(root)) return null;
            var folders = Directory.GetDirectories(root).Select(Path.GetFileName).ToList();
            bool Has(string folder) => folders.Contains(folder, StringComparer.OrdinalIgnoreCase);
            var kind = Has("BDMV") ? DiscKind.BluRay : Has("VIDEO_TS") ? DiscKind.Dvd : DiscKind.Data;
            return new DiscContents(kind, string.IsNullOrWhiteSpace(name) ? null : name, root);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The media files among a disc's other files. Windows' own .cda stand-ins are not media.</summary>
    internal static IReadOnlyList<string> FilesIn(string? folder)
    {
        if (folder is null) return [];
        try
        {
            return MediaFiles.Expand([folder]).Take(999).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    internal static Disc? FromToc(string drive, DiscToc? toc, string? folder)
    {
        var sound = toc?.Sound() ?? [];
        if (sound.Count == 0) return null;
        return new Disc(drive, toc!.Id,
            sound.Select(t => new DiscSong(t.Number, t.Length, AudioCd.Address(drive, t.Number))).ToList(),
            FilesIn(folder));
    }
}

public sealed class NoDiscDrives : IDiscDrives
{
    public IReadOnlyList<string> Drives() => [];
    public string? Signature(string drive) => null;
    public Disc? Read(string drive) => null;
    public bool Eject(string drive) => false;
}
