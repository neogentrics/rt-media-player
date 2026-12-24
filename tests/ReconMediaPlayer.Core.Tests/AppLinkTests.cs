using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using ReconMediaPlayer.Core.Suite;
using ReconMediaPlayer.Core.Suite.Link;

namespace ReconMediaPlayer.Core.Tests;

public sealed class AppLinkTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-l-").FullName;
    private readonly List<string> _opened = [];
    private readonly List<string> _asked = [];
    private bool _answer = true;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Shared => Path.Combine(_folder, "s");

    private sealed class Safe : IKeySafe
    {
        private readonly byte[] _key = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
        public byte[]? Key() => _key;
    }

    private AppLink Link(IKeySafe? safe = null) => new(Shared, Path.Combine(_folder, "d"), "1.12.0",
        new LinkStore(Path.Combine(_folder, "d"), safe),
        (name, _) =>
        {
            _asked.Add(name);
            return Task.FromResult(_answer);
        },
        path =>
        {
            _opened.Add(path);
            return Task.CompletedTask;
        },
        () => Task.FromResult(new LinkStatus("open", "Playing: “a.mp3”")));

    private static string Endpoint(string shared)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(shared, InstalledFile.Id + ".json")));
        return file.RootElement.GetProperty("endpoint").GetString()!;
    }

    private Task<JsonElement> Call(string method, object parameters) =>
        LinkWire.Call(Endpoint(Shared), method, parameters, TimeSpan.FromSeconds(10));

    private async Task<string> Refused(string method, object parameters) =>
        (await Assert.ThrowsAsync<LinkException>(() => Call(method, parameters))).Code;

    private string File_(string name)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, []);
        return path;
    }

    [Fact]
    public async Task NothingListensUntilItIsStartedOrAfterItStops()
    {
        using var link = Link();
        Assert.False(File.Exists(Path.Combine(Shared, InstalledFile.Id + ".json")));

        Assert.True(link.Start());
        var endpoint = Endpoint(Shared);
        var hello = await Call("hello", new { });
        Assert.Equal("rt-media-player", hello.GetProperty("app").GetString());
        Assert.Equal(1, hello.GetProperty("protocol").GetInt32());
        Assert.Equal(["audio", "video"], hello.GetProperty("accepts").EnumerateArray().Select(a => a.GetString()));

        link.Stop();
        Assert.False(File.Exists(Path.Combine(Shared, InstalledFile.Id + ".json")));
        await Assert.ThrowsAsync<LinkException>(() => LinkWire.Call(endpoint, "hello", new { }, TimeSpan.FromSeconds(1)));

        // And it can be turned on again.
        Assert.True(link.Start());
        await Call("hello", new { });
    }

    [Fact]
    public async Task OnlyALinkedAppCanHaveAFilePlayed()
    {
        using var link = Link();
        Assert.True(link.Start());
        var song = File_("a.mp3");

        Assert.Equal("not_linked", await Refused("open_document", new { app = "rt-audio-studio", key = "x", path = song }));
        Assert.Empty(_opened);

        var paired = await Call("pair", new { app = "rt-audio-studio", name = "RT Audio Studio\u202e\n" });
        Assert.Equal(["RT Audio Studio"], _asked);
        var key = paired.GetProperty("key").GetString()!;
        Assert.Matches("^[0-9a-f]{64}$", key);
        var me = new { app = "rt-audio-studio", key };

        await Call("open_document", new { me.app, me.key, path = song });
        Assert.Equal([song], _opened);
        var status = await Call("status", me);
        Assert.Equal("open", status.GetProperty("state").GetString());

        Assert.Equal("not_linked", await Refused("open_document", new { me.app, key = new string('0', 64), path = song }));
        Assert.Equal("not_allowed", await Refused("open_document", new { me.app, me.key, text = "# Chapter" }));
        Assert.Equal("not_allowed", await Refused("open_document", new { me.app, me.key, path = @"\\server\share\a.mp3" }));
        Assert.Equal("not_allowed", await Refused("open_document", new { me.app, me.key, path = "a.mp3" }));
        Assert.Equal("not_allowed", await Refused("open_document", new { me.app, me.key, path = File_("run.exe") }));
        Assert.Equal("not_found", await Refused("open_document", new { me.app, me.key, path = Path.Combine(_folder, "gone.mp3") }));
        Assert.Equal("unknown_method", await Refused("delete_everything", me));
        Assert.Single(_opened);

        await Call("unlink", me);
        Assert.Equal("not_linked", await Refused("status", me));
    }

    [Fact]
    public async Task NoMeansNoAndIsNotAskedAgainAtOnce()
    {
        _answer = false;
        using var link = Link();
        Assert.True(link.Start());

        Assert.Equal("declined", await Refused("pair", new { app = "other", name = "Other" }));
        Assert.Equal("declined", await Refused("pair", new { app = "other", name = "Other" }));
        Assert.Single(_asked);
        Assert.Equal("bad_request", await Refused("pair", new { app = "../x", name = "Other" }));
        Assert.Equal("bad_request", await Refused("pair", new { app = InstalledFile.Id, name = "Me" }));
        Assert.Empty(link.Links.All());
    }

    [Fact]
    public void LinksAreKeptOnlyLocked()
    {
        var data = Path.Combine(_folder, "d");
        var key = new string('a', 64);

        new LinkStore(data, new Safe()).Set("other", new Link("Other", key));

        var file = File.ReadAllBytes(Path.Combine(data, "links.dat"));
        Assert.DoesNotContain(key, Encoding.UTF8.GetString(file));
        Assert.Equal(key, new LinkStore(data, new Safe()).Get("other")!.Key);

        // With no safe place: kept while the app runs, and what was saved is left alone.
        var passing = new LinkStore(data, null);
        Assert.False(passing.Lasting);
        passing.Set("third", new Link("Third", key));
        Assert.NotNull(passing.Get("third"));
        Assert.Equal(file, File.ReadAllBytes(Path.Combine(data, "links.dat")));
    }

    [Fact]
    public void WindowsKeepsTheKeyLocked()
    {
        if (!OperatingSystem.IsWindows()) return;
        var safe = KeySafe.ForThisComputer(_folder);

        var key = safe.Key();

        Assert.Equal(32, key!.Length);
        Assert.Equal(key, safe.Key());
        Assert.NotEqual(key, File.ReadAllBytes(Path.Combine(_folder, "link-key.dat")));
    }

    [Fact]
    public async Task FindsAnotherAppLinksWithItAndUnlinks()
    {
        // Another app, playing by the same rules.
        var endpoint = LinkWire.Endpoint(Path.Combine(_folder, "o"));
        Directory.CreateDirectory(Path.Combine(_folder, "o"));
        Directory.CreateDirectory(Shared);
        File.WriteAllText(Path.Combine(Shared, "rt-markdown-reader.json"),
            JsonSerializer.Serialize(new { protocol = 1, id = "rt-markdown-reader", name = "RT Markdown Reader", endpoint }));
        // One whose file says to go somewhere else is not listened to.
        File.WriteAllText(Path.Combine(Shared, "bad.json"),
            JsonSerializer.Serialize(new { protocol = 1, id = "bad", name = "Bad", endpoint = "http://example.com" }));
        var asked = new List<string>();
        using var stop = new CancellationTokenSource();
        var other = OtherApp(endpoint, asked, stop.Token);

        using var link = Link(new Safe());
        var found = Assert.Single(await link.Found());
        Assert.Equal("rt-markdown-reader", found.Id);

        await link.PairWith(found.Id);
        Assert.Equal(new string('b', 64), link.Links.Get(found.Id)!.Key);

        await link.Unlink(found.Id);
        Assert.Null(link.Links.Get(found.Id));
        Assert.Contains("unlink", asked);

        stop.Cancel();
        await other;
    }

    private static async Task OtherApp(string endpoint, List<string> asked, CancellationToken stop)
    {
        var name = OperatingSystem.IsWindows() ? endpoint[@"\\.\pipe\".Length..] : endpoint;
        NamedPipeServerStream Door() => new(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var door = Door();
        try
        {
            while (true)
            {
                await door.WaitForConnectionAsync(stop);
                using var caller = door;
                door = Door();
                var line = new StringBuilder();
                var one = new byte[1];
                while (await caller.ReadAsync(one, stop) == 1 && one[0] != '\n') line.Append((char)one[0]);
                using var request = JsonDocument.Parse(line.ToString());
                var method = request.RootElement.GetProperty("method").GetString()!;
                asked.Add(method);
                object result = method == "pair" ? new { key = new string('b', 64) } : new { protocol = 1 };
                await caller.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { id = 1, result }) + "\n"), stop);
                await caller.FlushAsync(stop);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            door.Dispose();
        }
    }

    [Fact]
    public void OnlyASuiteAppThatIsReallyThereCanBeOpened()
    {
        var installed = Path.Combine(Shared, "installed");
        Directory.CreateDirectory(installed);
        var program = File_(OperatingSystem.IsWindows() ? "app.exe" : "app");
        void Says(string id, string launch) =>
            File.WriteAllText(Path.Combine(installed, id + ".json"), JsonSerializer.Serialize(new { id, launch }));

        Says("rt-press", program);
        Assert.Equal(program, SuiteApps.Installed(Shared, "rt-press"));

        Says("rt-press", @"\\server\share\app.exe");
        Assert.Null(SuiteApps.Installed(Shared, "rt-press"));
        Says("rt-press", "app.exe");
        Assert.Null(SuiteApps.Installed(Shared, "rt-press"));
        Says("rt-press", program + ".gone");
        Assert.Null(SuiteApps.Installed(Shared, "rt-press"));
        Says("something-else", program);
        Assert.Null(SuiteApps.Installed(Shared, "something-else"));
    }
}
