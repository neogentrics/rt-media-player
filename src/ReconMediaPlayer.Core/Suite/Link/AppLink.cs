using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text.Json;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Suite.Link;

/// <summary>Another app that is running with App Link on.</summary>
public sealed record FoundApp(string Id, string Name, string Endpoint, int Protocol, int MinProtocol);

/// <summary>What this app is doing, for a linked app: "idle" or "open", and a short line.</summary>
public sealed record LinkStatus(string State, string Line);

/// <summary>
/// App Link for this app (docs/app-link.md in RT Markdown Reader, protocol 1): while it is on,
/// Recon apps on this computer can link with this one, once the person says yes, and then ask it
/// to play a file. Nothing listens until <see cref="Start"/>.
/// </summary>
/// <param name="folder">The suite's shared App Link folder.</param>
/// <param name="dataFolder">This app's own folder.</param>
/// <param name="ask">Asks the person whether to link the app of this name.</param>
/// <param name="open">Plays a file a linked app sent.</param>
/// <param name="status">What is open now.</param>
public sealed class AppLink(
    string folder,
    string dataFolder,
    string version,
    LinkStore links,
    Func<string, CancellationToken, Task<bool>> ask,
    Func<string, Task> open,
    Func<Task<LinkStatus>> status) : IDisposable
{
    public const string Name = "RT Media Player";
    private static readonly string[] Accepts = ["audio", "video"];
    private static readonly TimeSpan Declined = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(60);

    private readonly string _presence = Path.Combine(folder, InstalledFile.Id + ".json");
    private readonly Dictionary<string, DateTime> _declined = [];
    private readonly SemaphoreSlim _connections = new(16);
    private CancellationTokenSource? _running;
    private int _asking;

    /// <summary>How long the person has to answer.</summary>
    public TimeSpan AskTime { get; init; } = TimeSpan.FromMinutes(2);

    public bool Running => _running is not null;

    public LinkStore Links => links;

    /// <summary>False when it cannot listen here; nothing is left behind.</summary>
    public bool Start()
    {
        if (_running is not null) return true;
        var endpoint = LinkWire.Endpoint(dataFolder);
        NamedPipeServerStream first;
        try
        {
            Directory.CreateDirectory(dataFolder);
            // Left behind by a crash. Only one copy of the app runs, so it is nobody else's.
            if (!OperatingSystem.IsWindows()) File.Delete(endpoint);
            first = Door(endpoint);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or System.Net.Sockets.SocketException)
        {
            return false;
        }
        var running = _running = new CancellationTokenSource();
        _ = Serve(endpoint, first, running.Token);
        try
        {
            Directory.CreateDirectory(folder);
            var draft = $"{_presence}.{Environment.ProcessId}.tmp";
            File.WriteAllText(draft, JsonSerializer.Serialize(new
            {
                protocol = LinkWire.Protocol, id = InstalledFile.Id, name = Name, version, endpoint
            }));
            File.Move(draft, _presence, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Stop();
            return false;
        }
        return true;
    }

    public void Stop()
    {
        if (_running is null) return;
        try
        {
            File.Delete(_presence);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        _running.Cancel();
        _running = null;
    }

    public void Dispose() => Stop();

    private static NamedPipeServerStream Door(string endpoint) => new(LinkWire.PipeName(endpoint), PipeDirection.InOut,
        NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private async Task Serve(string endpoint, NamedPipeServerStream door, CancellationToken stop)
    {
        try
        {
            while (true)
            {
                await door.WaitForConnectionAsync(stop);
                var caller = door;
                // The next one is made before this one is answered or closed, so nobody is turned away.
                door = Door(endpoint);
                if (_connections.Wait(0)) _ = Answer(caller, stop);
                else caller.Dispose();
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or UnauthorizedAccessException)
        {
        }
        finally
        {
            door.Dispose();
        }
    }

    private async Task Answer(NamedPipeServerStream pipe, CancellationToken stop)
    {
        try
        {
            await using var caller = pipe;
            var lines = new LinkWire.Lines(caller);
            while (true)
            {
                using var quiet = CancellationTokenSource.CreateLinkedTokenSource(stop);
                quiet.CancelAfter(Quiet);
                var line = await lines.Read(quiet.Token);
                if (line is null) return;
                using var request = JsonDocument.Parse(line);
                var root = request.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return;
                object? id = root.TryGetProperty("id", out var given) ? given.Clone() : null;
                var parameters = root.TryGetProperty("params", out var p) ? p : default;
                object reply;
                try
                {
                    reply = new { id, result = await Handle(LinkWire.Text(root, "method"), parameters, stop) };
                }
                catch (LinkException e)
                {
                    reply = new { id, error = new { code = e.Code, message = e.Message } };
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    reply = new { id, error = new { code = "failed", message = $"{Name} couldn't do that." } };
                }
                await LinkWire.Send(caller, reply, stop);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or JsonException or ObjectDisposedException)
        {
        }
        finally
        {
            _connections.Release();
        }
    }

    private async Task<object> Handle(string? method, JsonElement parameters, CancellationToken stop)
    {
        switch (method)
        {
            case "hello":
                return new { protocol = LinkWire.Protocol, minProtocol = 1, app = InstalledFile.Id, name = Name, version, accepts = Accepts };
            case "pair":
                return await Pair(parameters, stop);
            case "open_document":
                Caller(parameters);
                await open(FileToOpen(parameters));
                return new { opened = true };
            case "status":
                Caller(parameters);
                var now = await status();
                var line = LinkWire.Clean(now.Line);
                return now.State == "open" && line.Length > 0 ? new { state = "open", line } : (object)new { state = "idle" };
            case "unlink":
                links.Remove(Caller(parameters));
                return new { unlinked = true };
            default:
                throw new LinkException("unknown_method", $"{Name} doesn't have that method.");
        }
    }

    // The id of the linked app asking, once its key has been checked.
    private string Caller(JsonElement parameters)
    {
        var id = LinkWire.Text(parameters, "app");
        var link = LinkWire.ValidId(id) ? links.Get(id!) : null;
        if (link is null || !LinkWire.SameKey(LinkWire.Text(parameters, "key"), link.Key))
            throw new LinkException("not_linked", "That app isn't linked. Link it first.");
        return id!;
    }

    // Only a sound, video or playlist file that is on this computer.
    private static string FileToOpen(JsonElement parameters)
    {
        var path = LinkWire.Text(parameters, "path");
        if (string.IsNullOrEmpty(path))
            throw new LinkException(LinkWire.Text(parameters, "text") is null ? "bad_request" : "not_allowed",
                $"{Name} plays files. Send the file's path.");
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
            throw new LinkException("not_allowed", "Only a file on this computer can be opened.");
        if (!MediaFiles.IsMedia(path) && Path.GetExtension(path).ToLowerInvariant() is not (".m3u" or ".m3u8"))
            throw new LinkException("not_allowed", $"{Name} doesn't play that kind of file.");
        return File.Exists(path) ? path : throw new LinkException("not_found", "That file isn't there.");
    }

    private async Task<object> Pair(JsonElement parameters, CancellationToken stop)
    {
        var id = LinkWire.Text(parameters, "app");
        if (!LinkWire.ValidId(id) || id == InstalledFile.Id) throw new LinkException("bad_request", "Give the app's id.");
        var shown = LinkWire.Clean(LinkWire.Text(parameters, "name"));
        if (shown.Length == 0) throw new LinkException("bad_request", "Give the app's name.");
        if (Interlocked.CompareExchange(ref _asking, 1, 0) != 0)
            throw new LinkException("busy", $"{Name} is already asking something.");
        try
        {
            lock (_declined)
                if (_declined.TryGetValue(id!, out var at) && DateTime.UtcNow - at < Declined)
                    throw new LinkException("declined", "The link was declined.");
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
            limit.CancelAfter(AskTime);
            bool yes;
            try
            {
                yes = await ask(shown, limit.Token).WaitAsync(limit.Token);
            }
            catch (OperationCanceledException)
            {
                throw new LinkException("timed_out", "Nobody answered.");
            }
            if (!yes)
            {
                lock (_declined) _declined[id!] = DateTime.UtcNow;
                throw new LinkException("declined", "The link was declined.");
            }
        }
        finally
        {
            Interlocked.Exchange(ref _asking, 0);
        }
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        links.Set(id!, new Link(shown, key));
        return new { key, app = InstalledFile.Id, name = Name };
    }

    // ---- reaching the other apps

    /// <summary>Every other app that has left a file in the folder and answers.</summary>
    public async Task<IReadOnlyList<FoundApp>> Found()
    {
        string[] files;
        try
        {
            files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json") : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
        var seen = await Task.WhenAll(files.Select(Look));
        return seen.OfType<FoundApp>().ToList();
    }

    private static async Task<FoundApp?> Look(string file)
    {
        var id = Path.GetFileNameWithoutExtension(file);
        if (id == InstalledFile.Id || !LinkWire.ValidId(id)) return null;
        try
        {
            if (new FileInfo(file).Length > 64 * 1024) return null;
            using var info = JsonDocument.Parse(await File.ReadAllTextAsync(file));
            var root = info.RootElement;
            var endpoint = LinkWire.Text(root, "endpoint");
            if (LinkWire.Number(root, "protocol") == 0 || LinkWire.Text(root, "id") != id || !LinkWire.ValidEndpoint(endpoint)) return null;
            var hello = await LinkWire.Call(endpoint!, "hello", new { }, TimeSpan.FromSeconds(1.5));
            var protocol = LinkWire.Number(hello, "protocol");
            return new FoundApp(id, LinkWire.Clean(LinkWire.Text(root, "name"), id), endpoint!,
                protocol > 0 ? protocol : LinkWire.Number(root, "protocol"), Math.Max(1, LinkWire.Number(hello, "minProtocol")));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or LinkException)
        {
            return null;
        }
    }

    private async Task<FoundApp> Reach(string id) =>
        (await Found()).FirstOrDefault(a => a.Id == id) ?? throw new LinkException("not_running", "That app isn't running.");

    /// <summary>Asks another app to link with this one. The person answers over there.</summary>
    public async Task PairWith(string id)
    {
        var app = await Reach(id);
        var result = await LinkWire.Call(app.Endpoint, "pair",
            new { app = InstalledFile.Id, name = Name, protocol = LinkWire.Protocol, minProtocol = 1, accepts = Accepts },
            AskTime + TimeSpan.FromSeconds(5));
        var key = LinkWire.Text(result, "key");
        if (key is not { Length: >= 32 and <= 256 }) throw new LinkException("failed", "That app didn't finish linking.");
        links.Set(id, new Link(app.Name, key));
    }

    /// <summary>Forgets a link here, and tells the other app if it is there to hear it.</summary>
    public async Task Unlink(string id)
    {
        var link = links.Get(id);
        if (link is null) return;
        links.Remove(id);
        try
        {
            var app = await Reach(id);
            await LinkWire.Call(app.Endpoint, "unlink", new { app = InstalledFile.Id, key = link.Key }, TimeSpan.FromSeconds(3));
        }
        catch (LinkException)
        {
            // It isn't running, or has forgotten already.
        }
    }

    /// <summary>The line a linked, running app gives about what it is doing; empty when it says nothing.</summary>
    public async Task<string> LineOf(FoundApp app)
    {
        if (links.Get(app.Id) is not { } link) return "";
        try
        {
            var result = await LinkWire.Call(app.Endpoint, "status", new { app = InstalledFile.Id, key = link.Key }, TimeSpan.FromSeconds(2.5));
            return LinkWire.Text(result, "state") is "open" or "busy" ? LinkWire.Clean(LinkWire.Text(result, "line")) : "";
        }
        catch (LinkException)
        {
            return "";
        }
    }
}
