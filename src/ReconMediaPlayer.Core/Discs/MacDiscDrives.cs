using System.Diagnostics;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>
/// A Mac mounts an Audio CD as a volume with one AIFF file a track, and a .TOC.plist beside
/// them, so the tracks are played as files. A DVD is a volume with a VIDEO_TS folder. A "drive"
/// here is that volume's folder. Not yet tried with a real Mac drive.
/// </summary>
public sealed class MacDiscDrives : IDiscDrives
{
    private readonly string _volumes;

    public MacDiscDrives(string volumes = "/Volumes") => _volumes = volumes;

    public IReadOnlyList<string> Drives()
    {
        try
        {
            return Directory.GetDirectories(_volumes).Where(v => File.Exists(Path.Combine(v, ".TOC.plist")) || IsVideo(v))
                .Order(StringComparer.Ordinal).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public DriveKind Kind(string drive) => IsVideo(drive) ? DriveKind.Dvd : DriveKind.Cd;

    public string? Signature(string drive) => Tracks(drive) is { Count: > 0 } tracks
        ? DiscNaming.Of(string.Join(' ', tracks.Select(t => t.Length)))
        : IsVideo(drive) ? Path.GetFileName(drive) : null;

    public DiscContents? Contents(string drive) => IsVideo(drive) ? DiscDrives.ContentsOf(drive, Path.GetFileName(drive)) : null;

    private static bool IsVideo(string volume)
    {
        try
        {
            return Directory.Exists(Path.Combine(volume, "VIDEO_TS"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public Disc? Read(string drive)
    {
        var tracks = Tracks(drive);
        if (tracks.Count == 0) return null;
        // An AIFF file from a CD is its header and then 176,400 bytes a second of sound.
        var songs = tracks.Select((t, i) => new DiscSong(i + 1,
            TimeSpan.FromSeconds(Math.Max(0, t.Length - 4096) / 176400d), t.FullName)).ToList();
        return new Disc(drive, DiscNaming.Of(string.Join(' ', tracks.Select(t => t.Length))), songs, []);
    }

    public bool Eject(string drive)
    {
        try
        {
            using var tool = Process.Start(new ProcessStartInfo("/usr/sbin/diskutil", ["eject", drive])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            return tool is not null && tool.WaitForExit(30000) && tool.ExitCode == 0;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    private static List<FileInfo> Tracks(string drive)
    {
        try
        {
            if (!File.Exists(Path.Combine(drive, ".TOC.plist"))) return [];
            return new DirectoryInfo(drive).GetFiles("*.aiff").OrderBy(f => f.Name, NaturalOrder.Instance).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
