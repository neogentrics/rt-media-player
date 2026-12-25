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
    private const uint GetConfiguration = 0x00024058;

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

    public DriveKind Kind(string drive)
    {
        using var handle = OpenDrive(drive);
        if (handle.IsInvalid) return DriveKind.Cd;
        // Ask for one feature, number 0: the list of profiles. The rest is left empty.
        var ask = new byte[24];
        ask[4] = 2;
        var answer = new byte[1024];
        return DeviceIoControl(handle, GetConfiguration, ask, ask.Length, answer, answer.Length, out var length, IntPtr.Zero)
            ? DriveKinds.FromProfiles(answer, length)
            : DriveKind.Cd;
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
        return DiscDrives.FromToc(drive, DiscToc.FromWindows(table), drive + @"\");
    }

    public DiscContents? Contents(string drive)
    {
        try
        {
            var disc = new DriveInfo(drive);
            return disc.IsReady ? DiscDrives.ContentsOf(drive + @"\", disc.VolumeLabel) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    public bool Eject(string drive)
    {
        using var handle = OpenDrive(drive);
        return !handle.IsInvalid && DeviceIoControl(handle, EjectMedia, IntPtr.Zero, 0, null, 0, out _, IntPtr.Zero);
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

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize,
        [Out] byte[]? output, int outputSize, out int returned, IntPtr overlapped);
}
