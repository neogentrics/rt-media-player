using ReconMediaPlayer.Core.Discs;

namespace ReconMediaPlayer.Core.Tests;

public class DriveKindTests
{
    // Header, the profile list's four bytes, then the profiles.
    private static byte[] Answer(params int[] profiles) =>
    [
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3, (byte)(profiles.Length * 4),
        .. profiles.SelectMany(p => new byte[] { (byte)(p >> 8), (byte)p, 0, 0 })
    ];

    [Theory]
    [InlineData(DriveKind.Cd, new[] { 0x0A, 0x09, 0x08 })]
    [InlineData(DriveKind.Dvd, new[] { 0x2B, 0x10, 0x09, 0x08 })]
    [InlineData(DriveKind.BluRay, new[] { 0x41, 0x40, 0x10, 0x08 })]
    public void TheBestProfileNamesTheDrive(DriveKind kind, int[] profiles)
    {
        var answer = Answer(profiles);
        Assert.Equal(kind, DriveKinds.FromProfiles(answer, answer.Length));
    }

    [Fact]
    public void AShortOrEmptyAnswerIsACdDrive() => Assert.Equal(DriveKind.Cd, DriveKinds.FromProfiles(new byte[1024], 0));

    [Fact]
    public void LinuxSaysWhatADriveReads()
    {
        Assert.Equal(DriveKind.Cd, DriveKinds.FromUdev(["E:ID_CDROM=1", "E:ID_CDROM_CD_R=1"]));
        Assert.Equal(DriveKind.Dvd, DriveKinds.FromUdev(["E:ID_CDROM=1", "E:ID_CDROM_DVD=1"]));
        Assert.Equal(DriveKind.BluRay, DriveKinds.FromUdev(["E:ID_CDROM_DVD=1", "E:ID_CDROM_BD=1"]));
    }
}
