namespace ReconMediaPlayer.Core.Library;

/// <summary>A drive that can be taken out, such as a USB stick, while it is plugged in.</summary>
public sealed record UsbDrive(string Root, string Name);

public static class UsbDrives
{
    /// <summary>
    /// What is plugged in now. It may wait on a slow drive, so it is not asked on the window's thread.
    /// Windows calls a USB hard disk a fixed disk, so only sticks and cards are found there.
    /// </summary>
    public static IReadOnlyList<UsbDrive> Find()
    {
        try
        {
            // For developing without a stick: each folder in this one is a made-up drive.
            if (Environment.GetEnvironmentVariable("RMP_USB_VOLUMES") is { Length: > 0 } made) return In(made);
            if (OperatingSystem.IsWindows())
                return DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Removable && d.IsReady)
                    .Select(d => new UsbDrive(d.Name, d.VolumeLabel is { Length: > 0 } label ? $"{label} ({d.Name[..2]})" : d.Name[..2]))
                    .ToList();
            if (OperatingSystem.IsLinux()) return FromMounts(File.ReadLines("/proc/mounts"));
            // A Mac lists everything it has mounted here; its own disk is a link, and a CD or DVD shows what it is.
            if (OperatingSystem.IsMacOS())
                return In("/Volumes").Where(d => !File.Exists(Path.Combine(d.Root, ".TOC.plist")) && !Directory.Exists(Path.Combine(d.Root, "VIDEO_TS"))).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        return [];
    }

    private static List<UsbDrive> In(string folder) => !Directory.Exists(folder) ? [] :
        new DirectoryInfo(folder).GetDirectories().Where(d => d.LinkTarget is null)
            .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(d => new UsbDrive(d.FullName, d.Name)).ToList();

    /// <summary>Linux desktops mount what is plugged in under /media or /run/media.</summary>
    public static IReadOnlyList<UsbDrive> FromMounts(IEnumerable<string> lines)
    {
        List<UsbDrive> found = [];
        foreach (var line in lines)
        {
            var parts = line.Split(' ');
            if (parts.Length < 2 || !parts[0].StartsWith("/dev/", StringComparison.Ordinal) ||
                parts[0].StartsWith("/dev/sr", StringComparison.Ordinal)) continue;
            // Spaces in a mount point are written as \040.
            var at = parts[1].Replace(@"\040", " ");
            if (at.StartsWith("/media/", StringComparison.Ordinal) || at.StartsWith("/run/media/", StringComparison.Ordinal))
                found.Add(new UsbDrive(at, at[(at.LastIndexOf('/') + 1)..]));
        }
        return found;
    }
}
