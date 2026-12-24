using ReconMediaPlayer.Core.Library;

namespace ReconMediaPlayer.Core.Tests;

public class UsbDriveTests
{
    [Fact]
    public void OnlyWhatIsPluggedInIsFoundAmongLinuxMounts()
    {
        var found = UsbDrives.FromMounts(
        [
            "/dev/sda2 / ext4 rw 0 0",
            "/dev/sdb1 /media/sam/CAR\\040STICK vfat rw 0 0",
            "/dev/sdc1 /run/media/sam/CARD exfat rw 0 0",
            "/dev/sr0 /media/sam/DISC iso9660 ro 0 0",
            "server:/music /media/share nfs rw 0 0"
        ]);

        Assert.Equal(["CAR STICK", "CARD"], found.Select(d => d.Name));
    }
}
