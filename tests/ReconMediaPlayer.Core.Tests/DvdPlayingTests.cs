using System.Runtime.InteropServices;
using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.Core.Tests;

/// <summary>Plays a home-made DVD: two videos made with ffmpeg and joined, as a disc joins its parts,
/// so the clock inside starts again half way.</summary>
public sealed class DvdPlayingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-dvd-play-").FullName;
    private readonly PlayerEngine _engine = new("--aout=dummy");

    public void Dispose()
    {
        _engine.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task TheJoinedPartsHaveOneClockNamedTracksAndSeeking()
    {
        if (MakeDisc() is not { } address) return;

        _engine.Open(address);
        await Until(() => _engine.State == PlayerState.Playing && Colour() == "red" && _engine.SoundTracks.Count == 2);

        Assert.Equal(TimeSpan.FromSeconds(12), _engine.Duration);
        Assert.Equal(["English", "Français"], _engine.SoundTracks.Select(t => t.Name));
        Assert.Equal(2, _engine.FileChapters.Count);
        // A widescreen DVD stores its picture squeezed: 720 across stands for a 16:9 screen.
        await Until(() => _engine.PixelAspect is > 1.1 and < 1.3);

        // The second part begins its own clock at nothing; the disc's clock goes on.
        await Until(() => Colour() == "green" && _engine.Position > TimeSpan.FromSeconds(6));
        _engine.Seek(TimeSpan.FromSeconds(2));
        await Until(() => Colour() == "red");
        Assert.InRange(_engine.Position.TotalSeconds, 1, 5);
        _engine.Seek(TimeSpan.FromSeconds(9));
        await Until(() => Colour() == "green");
        Assert.InRange(_engine.Position.TotalSeconds, 8, 12);

        await Until(() => _engine.State == PlayerState.Ended);
    }

    [Fact]
    public async Task PlayingStartsPartWayThroughWhenAsked()
    {
        if (MakeDisc() is not { } address) return;

        _engine.Open(address, from: TimeSpan.FromSeconds(8));

        await Until(() => Colour() == "green");
        Assert.InRange(_engine.Position.TotalSeconds, 7, 11);
    }

    [Fact]
    public async Task ADiscThatCannotBeReadSaysSoInsteadOfPlaying()
    {
        _engine.Open(DvdAddress.Address(_folder, 1));

        await Until(() => _engine.State == PlayerState.Failed);
    }

    // Six seconds red, then six green, with two sound tracks. Null where ffmpeg can't make them.
    private string? MakeDisc()
    {
        var videos = Directory.CreateDirectory(Path.Combine(_folder, "VIDEO_TS")).FullName;
        var parts = new List<byte[]>();
        foreach (var colour in new[] { "red", "green" })
        {
            var path = Path.Combine(_folder, colour + ".mpg");
            if (!Ffmpeg.TryMake(path, $"-f lavfi -i color=c={colour}:s=720x480:r=30000/1001:d=6 -f lavfi -i sine=frequency=440:sample_rate=48000:d=6 " +
                    "-f lavfi -i sine=frequency=880:sample_rate=48000:d=6 -map 0:v -map 1:a -map 2:a -target ntsc-dvd -aspect 16:9 -b:v 3M"))
                return null;
            parts.Add(File.ReadAllBytes(path));
        }
        var sectors = parts.Select(p => p.Length / DvdDisc.SectorSize).ToArray();
        File.WriteAllBytes(Path.Combine(videos, "VTS_01_1.VOB"), [.. parts[0].AsSpan(0, sectors[0] * DvdDisc.SectorSize), .. parts[1].AsSpan(0, sectors[1] * DvdDisc.SectorSize)]);
        TestDvd.Write(videos, [new TestDvd.Cell(0, sectors[0] - 1, 6), new TestDvd.Cell(sectors[0], sectors[0] + sectors[1] - 1, 6)]);
        return DvdAddress.Address(_folder, 1);
    }

    private string Colour()
    {
        var found = "";
        _engine.Video.TryRead((pixels, width, height) =>
        {
            var at = (height / 2 * width + width / 4) * 4;
            int b = Marshal.ReadByte(pixels, at), g = Marshal.ReadByte(pixels, at + 1), r = Marshal.ReadByte(pixels, at + 2);
            found = r > g + 40 && r > b + 40 ? "red" : g > r + 40 && g > b + 40 ? "green" : "";
        });
        return found;
    }

    private static async Task Until(Func<bool> condition)
    {
        var end = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            await Task.Delay(20);
        }
    }
}
