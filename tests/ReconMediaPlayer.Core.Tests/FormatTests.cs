using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Tests;

/// <summary>
/// The tried formats (docs/formats.md). ffmpeg makes a short file of each and the engine must
/// really decode it, which on Windows also checks that the trimmed engine kept what it needs.
/// Without ffmpeg these do nothing, unless RMP_REQUIRE_FFMPEG is set (as it is in CI).
/// </summary>
public sealed class FormatTests : IDisposable
{
    private const string Sound = "-f lavfi -i sine=frequency=440:sample_rate=48000 -ac 2 -t 3";
    private const string Both = "-f lavfi -i testsrc=size=320x240:rate=25 " + Sound + " -pix_fmt yuv420p";

    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("a.mp3", Sound + " -c:a libmp3lame", false)]
    [InlineData("a.m4a", Sound + " -c:a aac", false)]
    [InlineData("a.m4b", Sound + " -c:a aac -f mp4", false)]
    [InlineData("a.flac", Sound + " -c:a flac", false)]
    [InlineData("a.ogg", Sound + " -c:a libvorbis", false)]
    [InlineData("a.opus", Sound + " -c:a libopus", false)]
    [InlineData("a.wma", Sound + " -c:a wmav2", false)]
    [InlineData("a.aiff", Sound + " -c:a pcm_s16be", false)]
    [InlineData("a.ac3", Sound + " -c:a ac3", false)]
    [InlineData("h264.mp4", Both + " -c:v libx264 -c:a aac", true)]
    [InlineData("hevc.mkv", Both + " -c:v libx265 -c:a libopus", true)]
    [InlineData("vp9.webm", Both + " -c:v libvpx-vp9 -c:a libopus", true)]
    [InlineData("av1.mkv", Both + " -c:v libaom-av1 -cpu-used 8 -c:a flac", true)]
    [InlineData("h264.mov", Both + " -c:v libx264 -c:a pcm_s16le", true)]
    [InlineData("mpeg4.avi", Both + " -c:v mpeg4 -c:a libmp3lame", true)]
    [InlineData("wmv2.wmv", Both + " -c:v wmv2 -c:a wmav2", true)]
    [InlineData("mpeg2.mpg", Both + " -c:v mpeg2video -c:a mp2", true)]
    [InlineData("h264.ts", Both + " -c:v libx264 -c:a ac3", true)]
    [InlineData("ac3.mkv", Both + " -c:v libx264 -c:a ac3", true)]
    [InlineData("ac3.vob", Both + " -c:v mpeg2video -c:a ac3 -f vob", true)]
    [InlineData("h264.flv", Both + " -c:v libx264 -c:a aac", true)]
    [InlineData("theora.ogv", Both + " -c:v libtheora -c:a libvorbis", true)]
    public async Task Plays(string name, string arguments, bool picture)
    {
        var path = Path.Combine(_folder, name);
        if (!Ffmpeg.TryMake(path, arguments)) return;
        using var engine = new PlayerEngine("--aout=dummy");

        engine.Open(path);

        var (sound, pictures) = (0, 0);
        var end = DateTime.UtcNow.AddSeconds(30);
        while (engine.State is not (PlayerState.Ended or PlayerState.Failed))
        {
            var decoded = engine.Decoded;
            (sound, pictures) = (Math.Max(sound, decoded.Sound), Math.Max(pictures, decoded.Pictures));
            Assert.True(DateTime.UtcNow < end, "Timed out");
            await Task.Delay(50);
        }

        Assert.Equal(PlayerState.Ended, engine.State);
        // A short file can end between two readings, so the count is read once more.
        var last = engine.Decoded;
        (sound, pictures) = (Math.Max(sound, last.Sound), Math.Max(pictures, last.Pictures));
        // A bare AC-3 file needs a part of the engine that is GPL, so Windows doesn't ship it.
        if (name == "a.ac3" && OperatingSystem.IsWindows())
        {
            Assert.Equal(0, sound);
            return;
        }
        // A short file can end between two readings, so the count is read once more.
        var last = engine.Decoded;
        (sound, pictures) = (Math.Max(sound, last.Sound), Math.Max(pictures, last.Pictures));
        Assert.True(sound > 0, "No sound was decoded");
        if (picture) Assert.True(pictures > 0, "No picture was decoded");
    }
}
