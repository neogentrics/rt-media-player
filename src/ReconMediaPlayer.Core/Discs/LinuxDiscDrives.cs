using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>Asks the drive through the kernel's CD calls. A desktop session is allowed to.</summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxDiscDrives : IDiscDrives
{
    private const int ReadOnlyNoWait = 0x800;
    private const nuint DriveStatus = 0x5326, ReadHeader = 0x5305, ReadEntry = 0x5306, UnlockDoor = 0x5329, Eject_ = 0x5309;
    private const int DiscIn = 4, CurrentSlot = int.MaxValue;
    private const byte LeadOut = 0xAA, Sectors = 1; // addresses as sector numbers

    public IReadOnlyList<string> Drives()
    {
        try
        {
            return Directory.GetFiles("/dev", "sr*").Order(StringComparer.Ordinal).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public DriveKind Kind(string drive)
    {
        // A CD drive is block device 11, and the number on its name.
        try
        {
            return DriveKinds.FromUdev(File.ReadLines($"/run/udev/data/b11:{Path.GetFileName(drive)[2..]}"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return DriveKind.Cd;
        }
    }

    public string? Signature(string drive) => With(drive, handle =>
    {
        if (ioctl(handle, DriveStatus, CurrentSlot) != DiscIn) return null;
        // Where the disc ends tells most discs apart; taking one out shows as no disc at all.
        return Entry(handle, LeadOut) is { } end ? end.Start.ToString() : null;
    });

    public Disc? Read(string drive)
    {
        var toc = With(drive, handle =>
        {
            var header = new byte[2];
            if (ioctl(handle, ReadHeader, header) != 0 || header[0] < 1 || header[1] < header[0] || header[1] > 99) return null;
            List<TocTrack> tracks = [];
            for (int number = header[0]; number <= header[1]; number++)
            {
                if (Entry(handle, (byte)number) is not { } track) return null;
                tracks.Add(track);
            }
            return Entry(handle, LeadOut) is { } end ? new DiscToc(tracks, end.Start) : null;
        });
        return DiscDrives.FromToc(drive, toc, MountedAt(drive));
    }

    // A disc the system hasn't mounted can't be looked into.
    public DiscContents? Contents(string drive) =>
        MountedAt(drive) is { } folder ? DiscDrives.ContentsOf(folder, Path.GetFileName(folder)) : null;

    public bool Eject(string drive) => With(drive, handle =>
    {
        _ = ioctl(handle, UnlockDoor, 0);
        return ioctl(handle, Eject_, 0) == 0 ? "yes" : null;
    }) is not null;

    // struct cdrom_tocentry: track, address type and control (a half byte each), address form,
    // a byte of padding, the address, the data mode.
    private static TocTrack? Entry(int handle, byte number)
    {
        var entry = new byte[12];
        entry[0] = number;
        entry[2] = Sectors;
        if (ioctl(handle, ReadEntry, entry) != 0) return null;
        return new TocTrack(number, BitConverter.ToInt32(entry, 4), (entry[1] >> 4 & 0x04) != 0);
    }

    private static T? With<T>(string drive, Func<int, T?> ask) where T : class
    {
        var handle = open(drive, ReadOnlyNoWait);
        if (handle < 0) return null;
        try
        {
            return ask(handle);
        }
        finally
        {
            _ = close(handle);
        }
    }

    /// <summary>Where the system has mounted the disc's files, if it has.</summary>
    private static string? MountedAt(string drive)
    {
        try
        {
            foreach (var line in File.ReadLines("/proc/mounts"))
            {
                var parts = line.Split(' ');
                // Spaces in a mount point are written as \040.
                if (parts.Length > 1 && parts[0] == drive) return parts[1].Replace(@"\040", " ");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        return null;
    }

    [DllImport("libc.so.6", SetLastError = true)]
    private static extern int open(string path, int flags);

    [DllImport("libc.so.6")]
    private static extern int close(int handle);

    [DllImport("libc.so.6", SetLastError = true)]
    private static extern int ioctl(int handle, nuint request, int argument);

    [DllImport("libc.so.6", SetLastError = true)]
    private static extern int ioctl(int handle, nuint request, [In, Out] byte[] argument);
}
