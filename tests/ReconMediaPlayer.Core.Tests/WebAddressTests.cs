using System.Net;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.Core.Tests;

public sealed class WebAddressTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("https://example.com/a/song.mp3", "https://example.com/a/song.mp3")]
    [InlineData("  http://example.com:8000/radio  ", "http://example.com:8000/radio")]
    [InlineData("\"https://example.com/x.mp4\"", "https://example.com/x.mp4")]
    [InlineData("example.com/radio", "https://example.com/radio")]
    [InlineData("HTTPS://Example.com/A%20b", "https://example.com/A%20b")]
    public void AnAddressIsTakenAsPasted(string typed, string address)
    {
        Assert.True(WebAddress.TryParse(typed, out var found, out _));
        Assert.Equal(address, found);
        Assert.True(WebAddress.Is(found));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("hello")]
    [InlineData("two words.mp3")]
    [InlineData("ftp://example.com/a.mp3")]
    [InlineData("file:///etc/passwd")]
    [InlineData(@"\\server\share\a.mp3")]
    [InlineData(@"C:\music\a.mp3")]
    [InlineData("/home/me/a.mp3")]
    [InlineData("rtsp://example.com/live")]
    [InlineData("https://me:secret@example.com/a.mp3")]
    public void AnythingElseIsRefusedWithAReason(string typed)
    {
        Assert.False(WebAddress.TryParse(typed, out var address, out var why));
        Assert.Equal("", address);
        Assert.NotEqual("", why);
    }

    [Theory]
    [InlineData("https://example.com/music/Some%20Song.mp3", "Some Song (example.com)")]
    [InlineData("http://radio.example.com:8000/", "radio.example.com")]
    public void ItIsNamedByTheFileOrTheSite(string address, string title) =>
        Assert.Equal(title, WebAddress.TitleOf(address));

    [Theory]
    [InlineData(@"C:\a\b.mp3", false)]
    [InlineData("/home/me/b.mp3", false)]
    [InlineData(@"\\server\share\b.mp3", false)]
    [InlineData("https://example.com/b.mp3", true)]
    [InlineData("HTTP://example.com/b.mp3", true)]
    public void OnlyAnAddressIsAnAddress(string path, bool web) => Assert.Equal(web, WebAddress.Is(path));

    [Fact]
    public void ASavedPlaylistKeepsTheAddressAndDoesNotPlayItWhenReadBack()
    {
        var item = new QueueItem("https://example.com/radio", "Radio");
        var path = Path.Combine(_folder, "list.m3u8");

        M3u.Write(path, [item], null);

        Assert.Contains("https://example.com/radio", File.ReadAllText(path));
        var back = M3u.Read(path).Items.Single();
        Assert.Equal("https://example.com/radio", back.Path);
        Assert.Equal(QueueProblem.WebAddress, back.Problem); // a playlist never makes the app reach out
    }

    [Fact]
    public async Task ItPlaysFromAWebAddressAndHasItsLength()
    {
        MediaFactory.WriteWav(Path.Combine(_folder, "tone.wav"), seconds: 6);
        using var server = new LocalServer(_folder);
        using var engine = new PlayerEngine("--aout=dummy");

        engine.Open(server.Address("tone.wav"));

        await Until(() => engine.State == PlayerState.Playing && engine.Duration > TimeSpan.Zero);
        Assert.InRange(engine.Duration.TotalSeconds, 5.5, 6.5);
        Assert.True(server.Requests > 0);
    }

    [Fact]
    public async Task AnAddressThatAnswersNothingFailsInsteadOfHanging()
    {
        using var server = new LocalServer(_folder);
        using var engine = new PlayerEngine("--aout=dummy");

        engine.Open(server.Address("missing.wav")); // a 404

        await Until(() => engine.State is PlayerState.Failed or PlayerState.Ended);
    }

    private static async Task Until(Func<bool> condition)
    {
        var end = DateTime.UtcNow.AddSeconds(20);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            await Task.Delay(20);
        }
    }
}
