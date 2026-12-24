namespace ReconMediaPlayer.Core.Discs;

/// <summary>The best kind of disc a drive can read.</summary>
public enum DriveKind { Cd, Dvd, BluRay }

public static class DriveKinds
{
    /// <summary>
    /// From the drive's answer to "what can you read" (MMC GET CONFIGURATION, the profile list):
    /// an eight byte header, the feature's four, then four bytes a profile.
    /// </summary>
    public static DriveKind FromProfiles(byte[] data, int length)
    {
        var kind = DriveKind.Cd;
        length = Math.Min(length, data.Length);
        if (length < 12 || data[8] != 0 || data[9] != 0) return kind;
        var end = Math.Min(length, 12 + data[11]);
        for (var at = 12; at + 4 <= end; at += 4)
        {
            var profile = data[at] << 8 | data[at + 1];
            if (profile is >= 0x40 and <= 0x43) return DriveKind.BluRay;
            if (profile is >= 0x10 and <= 0x2B) kind = DriveKind.Dvd;
        }
        return kind;
    }

    /// <summary>From what Linux's device manager noted about the drive.</summary>
    public static DriveKind FromUdev(IEnumerable<string> lines)
    {
        var kind = DriveKind.Cd;
        foreach (var line in lines)
        {
            if (line == "E:ID_CDROM_BD=1") return DriveKind.BluRay;
            if (line == "E:ID_CDROM_DVD=1") kind = DriveKind.Dvd;
        }
        return kind;
    }
}
