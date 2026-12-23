using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>Asks the drive itself. Reading a disc this way needs no administrator rights.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsDiscDrives : IDiscDrives
{
    private const uint CheckVerify = 0x002D0800;
    private const uint EjectMedia = 0x002D4808;
    private const uint ReadToc = 0x00024000;
    private const int LeadOut = 0xAA;

    public IReadOnlyList<string> Drives()
    {
        try
        {
            return DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom).Select(d => d.Name[..2]).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public string? Signature(string drive)
    {
        using var handle = OpenDrive(drive);
        if (handle.IsInvalid) return null;
        var changes = new byte[4];
        return DeviceIoControl(handle, CheckVerify, IntPtr.Zero, 0, changes, changes.Length, out _, IntPtr.Zero)
            ? BitConverter.ToUInt32(changes).ToString()
            : null;
    }

    public Disc? Read(string drive)
    {
        using var handle = OpenDrive(drive);
        if (handle.IsInvalid) return null;
        var table = new byte[804];
        if (!DeviceIoControl(handle, ReadToc, IntPtr.Zero, 0, table, table.Length, out _, IntPtr.Zero)) return null;
        return DiscDrives.FromToc(drive, Parse(table), drive + @"\");
    }

    public bool Eject(string drive)
    {
        using var handle = OpenDrive(drive);
        return !handle.IsInvalid && DeviceIoControl(handle, EjectMedia, IntPtr.Zero, 0, null, 0, out _, IntPtr.Zero);
    }

    /// <summary>
    /// The system's table: two bytes of length, the first and last track numbers, then eight
    /// bytes a track, the last being the end of the disc. Addresses are minutes, seconds and
    /// sectors, counted from two seconds before the first sector.
    /// </summary>
    internal static DiscToc? Parse(byte[] table)
    {
        if (table.Length < 4) return null;
        int first = table[2], last = table[3];
        if (first < 1 || last < first || last > 99) return null;

        List<TocTrack> tracks = [];
        for (var i = 0; i <= last - first + 1; i++)
        {
            var at = 4 + i * 8;
            if (at + 8 > table.Length) return null;
            var number = table[at + 2];
            var sector = (table[at + 5] * 60 + table[at + 6]) * DiscToc.SectorsASecond + table[at + 7] - 150;
            if (number == LeadOut) return tracks.Count == 0 ? null : new DiscToc(tracks, sector);
            tracks.Add(new TocTrack(number, sector, (table[at + 1] & 0x04) != 0));
        }
        return null;
    }

    private static SafeFileHandle OpenDrive(string drive) =>
        CreateFile(@"\\.\" + drive, 0x80000000 /* read */, 3 /* shared */, IntPtr.Zero, 3 /* existing */, 0, IntPtr.Zero);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition,
        uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, IntPtr input, int inputSize,
        [Out] byte[]? output, int outputSize, out int returned, IntPtr overlapped);
}
