using System.Text;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.Core.Tests;

public sealed class SessionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void AQueueSavedByAnOlderVersionIsDropped()
    {
        var path = Path.Combine(_folder, "settings.json");
        File.WriteAllText(path, """
            {"Volume":30,"Queue":{"Items":[{"Path":"old.mp3","Title":"old"}],"Current":0,"Position":12.5,"Duration":60},
             "PlaylistPath":"list.m3u","PlaylistStamp":"AB","PlaylistHeld":["old.mp3"]}
            """);
        var store = new SessionStore(_folder);

        var settings = store.Load();
        store.Save(settings);

        Assert.Equal(30, settings.Volume);
        var kept = File.ReadAllText(path);
        Assert.DoesNotContain("old.mp3", kept);
        Assert.DoesNotContain("list.m3u", kept);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{\"Volume\":\"loud\"}")]
    public void ADamagedFileGivesAFreshStart(string content)
    {
        File.WriteAllText(Path.Combine(_folder, "settings.json"), content);

        var settings = new SessionStore(_folder).Load();

        Assert.Equal(80, settings.Volume);
    }

    [Fact]
    public void ValuesAnOlderFileLacksGetTheirDefaults()
    {
        File.WriteAllText(Path.Combine(_folder, "settings.json"), "{\"Muted\":true,\"SomethingNew\":1}", Encoding.UTF8);

        var settings = new SessionStore(_folder).Load();

        Assert.True(settings.Muted);
        Assert.Equal(1, settings.SubtitleSize);
    }
}
