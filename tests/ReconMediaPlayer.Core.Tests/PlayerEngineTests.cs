using System.Runtime.InteropServices;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.Core.Tests;

public class PlayerEngineTests : IDisposable
{
    public static IEnumerable<object[]> Times => Enumerable.Range(1, 40).Select(n => new object[] { n });

    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-test-").FullName;
    private readonly PlayerEngine _engine = new("--aout=dummy");

    public void Dispose()
    {
        _engine.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("tone.wav")]
    [InlineData("clip.avi")]
    public async Task PlaysToTheEnd(string name)
    {
        _engine.Open(Make(name, seconds: 1));

        await Until(() => _engine.State == PlayerState.Ended);
    }

    [Theory]
    [InlineData("tone.wav")]
    [InlineData("clip.avi")]
    public async Task Seeks(string name)
    {
        _engine.Open(Make(name, seconds: 8));
        await Until(() => _engine.State == PlayerState.Playing && _engine.Duration > TimeSpan.Zero);

        _engine.Seek(TimeSpan.FromSeconds(5));

        await Until(() => _engine.Position >= TimeSpan.FromSeconds(5));
        Assert.InRange(_engine.Duration.TotalSeconds, 7.5, 8.5);
    }

    [Theory]
    [MemberData(nameof(Times))]
    public async Task ThePictureFollowsASeek(int time)
    {
        _ = time;
        _engine.Open(Make("clip.avi", seconds: 8));
        await Until(() => Colour() == "red");

        _engine.Seek(TimeSpan.FromSeconds(4.2)); // second 4 is green

        await Until(() => Colour() == "green");
        Assert.Equal((64, 48), (_engine.Video.Width, _engine.Video.Height));
    }

    [Fact]
    public void HardwareDecodingIsOffUntilChosen() => Assert.False(_engine.HardwareDecoding);

    [Theory]
    [MemberData(nameof(Times))]
    public async Task VideoStillPlaysWithHardwareDecodingOnAndSwitchesWhilePlaying(int time)
    {
        _ = time;
        // No graphics card here, so the engine falls back to software: this proves the switch
        // does not break playing, not that a card is used.
        _engine.HardwareDecoding = true;
        _engine.Open(Make("clip.avi", seconds: 10));
        await Until(() => Colour() == "red");
        _engine.Seek(TimeSpan.FromSeconds(4.2));
        await Until(() => Colour() == "green");

        _engine.HardwareDecoding = false; // while playing: carries on from the same place
        await Until(() => _engine.State == PlayerState.Playing && _engine.Position > TimeSpan.FromSeconds(4));
        await Until(() => Colour() == "green");
        Assert.InRange(_engine.Position.TotalSeconds, 4, 8);
    }

    [Fact]
    public async Task PausingHoldsTheTime()
    {
        _engine.Open(Make("tone.wav", seconds: 8));
        await Until(() => _engine.Position > TimeSpan.FromSeconds(0.5));

        _engine.Pause();
        await Until(() => _engine.State == PlayerState.Paused);
        var held = _engine.Position;
        await Task.Delay(600);

        Assert.InRange((_engine.Position - held).TotalSeconds, -0.2, 0.2);
        _engine.Play();
        await Until(() => _engine.Position > held + TimeSpan.FromSeconds(0.5));
    }

    [Fact]
    public async Task TwiceTheSpeedTakesAboutHalfTheTime()
    {
        _engine.Speed = 2;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        _engine.Open(Make("tone.wav", seconds: 6));

        await Until(() => _engine.State == PlayerState.Ended);

        Assert.InRange(clock.Elapsed.TotalSeconds, 2, 5);
    }

    [Fact]
    public async Task AFileThatIsNotThereFails()
    {
        _engine.Open(Path.Combine(_folder, "missing.mp3"));

        await Until(() => _engine.State == PlayerState.Failed);
    }

    [Fact]
    public void VolumeAndSpeedStayInRange()
    {
        _engine.Volume = 500;
        _engine.Speed = 9;

        Assert.Equal(100, _engine.Volume);
        Assert.Equal(3, _engine.Speed);
    }

    [Fact]
    public async Task NothingCrashesAfterShutDown()
    {
        _engine.Open(Make("clip.avi", seconds: 4));
        await Until(() => _engine.Position > TimeSpan.Zero);

        _engine.Dispose();

        Assert.Equal(TimeSpan.Zero, _engine.Position);
        Assert.Equal(TimeSpan.Zero, _engine.Duration);
        Assert.Equal(1, _engine.PixelAspect);
        _engine.Volume = 10;
        _engine.Seek(TimeSpan.FromSeconds(1));
        _engine.Play();
        _engine.Stop();
    }

    private string Make(string name, double seconds)
    {
        var path = Path.Combine(_folder, name);
        if (name.EndsWith(".wav")) MediaFactory.WriteWav(path, seconds);
        else MediaFactory.WriteAvi(path, seconds);
        return path;
    }

    private string? Colour()
    {
        var pixel = 0;
        if (!_engine.Video.TryRead((buffer, width, height) =>
                pixel = Marshal.ReadInt32(buffer, (height / 2 * width + width / 2) * 4)))
            return null;
        var (red, green, blue) = ((pixel >> 16) & 255, (pixel >> 8) & 255, pixel & 255);
        if (red > 180 && green < 80 && blue < 80) return "red";
        if (green > 180 && red < 80 && blue < 80) return "green";
        if (blue > 180 && red < 80 && green < 80) return "blue";
        return null;
    }

    private async Task Until(Func<bool> condition)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var (last, gap) = (TimeSpan.Zero, TimeSpan.Zero);
        var seen = new List<string>();
        while (!condition())
        {
            var now = clock.Elapsed;
            if (now - last > gap) gap = now - last;
            last = now;
            var at = $"{Colour() ?? "-"}@{(int)_engine.Position.TotalSeconds}";
            if (seen.Count == 0 || seen[^1] != at) seen.Add(at);
            Assert.True(clock.Elapsed.TotalSeconds < 20, $"DIAG state {_engine.State} at {_engine.Position} of {_engine.Duration}, decoded {_engine.Decoded}, longest gap {gap.TotalMilliseconds:0} ms, seen {string.Join(' ', seen)}");
            await Task.Delay(20);
        }
    }
}

public class Stress1 : PlayerEngineTests;
public class Stress2 : PlayerEngineTests;
public class Stress3 : PlayerEngineTests;
public class Stress4 : PlayerEngineTests;
public class Stress5 : PlayerEngineTests;
public class Stress6 : PlayerEngineTests;
