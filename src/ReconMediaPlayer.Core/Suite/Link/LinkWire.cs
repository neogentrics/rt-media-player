using System.Globalization;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ReconMediaPlayer.Core.Suite.Link;

/// <summary>A refusal with a reason the other app can act on (docs/app-link.md, the error codes).</summary>
public sealed class LinkException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>
/// App Link's rules on the wire: one JSON object a line, over a named pipe on Windows and a Unix
/// socket elsewhere. Nothing here reaches another computer.
/// </summary>
public static partial class LinkWire
{
    public const int Protocol = 1;
    private const int MaxLine = 8 * 1024 * 1024;
    private const string PipePrefix = @"\\.\pipe\";

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,63}$")]
    private static partial Regex Ids();

    public static bool ValidId(string? id) => id is not null && Ids().IsMatch(id);

    /// <summary>Only ever a pipe or socket on this computer, whatever a file in the folder says.</summary>
    public static bool ValidEndpoint(string? endpoint)
    {
        if (string.IsNullOrEmpty(endpoint) || endpoint.Length > 1024) return false;
        if (!OperatingSystem.IsWindows()) return endpoint[0] == '/';
        if (!endpoint.StartsWith(PipePrefix, StringComparison.Ordinal)) return false;
        var name = endpoint[PipePrefix.Length..];
        return name.Length > 0 && !name.Contains('\\') && !name.Contains('/');
    }

    /// <summary>Where an app with this data folder listens.</summary>
    public static string Endpoint(string dataFolder)
    {
        if (!OperatingSystem.IsWindows()) return Path.Combine(dataFolder, "app-link.sock");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(dataFolder.ToLowerInvariant()));
        return PipePrefix + "rt-app-link-" + Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }

    // .NET takes a pipe's bare name on Windows, and a socket's whole path elsewhere.
    internal static string PipeName(string endpoint) => OperatingSystem.IsWindows() ? endpoint[PipePrefix.Length..] : endpoint;

    /// <summary>A name another app gave, safe to show: no control characters, nothing that turns text round.</summary>
    public static string Clean(string? name, string otherwise = "")
    {
        if (name is null) return otherwise;
        var kept = new StringBuilder();
        foreach (var c in name)
        {
            var kind = char.GetUnicodeCategory(c);
            if (kind is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator) continue;
            kept.Append(c);
        }
        var clean = kept.ToString().Trim();
        if (clean.Length > 80) clean = clean[..(char.IsHighSurrogate(clean[79]) ? 79 : 80)];
        return clean.Length == 0 ? otherwise : clean;
    }

    /// <summary>Compares two keys in the same time whatever they hold.</summary>
    public static bool SameKey(string? a, string? b) => CryptographicOperations.FixedTimeEquals(
        SHA256.HashData(Encoding.UTF8.GetBytes(a ?? "")), SHA256.HashData(Encoding.UTF8.GetBytes(b ?? "")));

    /// <summary>One request to another app, on its own connection.</summary>
    public static async Task<JsonElement> Call(string endpoint, string method, object parameters, TimeSpan timeout, CancellationToken stop = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(timeout);
        try
        {
            await using var pipe = new NamedPipeClientStream(".", PipeName(endpoint), PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(limit.Token);
            await Send(pipe, new { id = 1, method, @params = parameters }, limit.Token);
            var line = await new Lines(pipe).Read(limit.Token)
                ?? throw new LinkException("failed", "That app didn't answer.");
            using var reply = JsonDocument.Parse(line);
            var root = reply.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new LinkException("failed", "That app sent something unreadable.");
            if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
                throw new LinkException(Clean(Text(error, "code"), "failed"), Clean(Text(error, "message"), "That app couldn't do it."));
            return root.TryGetProperty("result", out var result) ? result.Clone()
                : throw new LinkException("failed", "That app sent something unreadable.");
        }
        catch (OperationCanceledException)
        {
            throw new LinkException("timed_out", "That app didn't answer.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or TimeoutException or System.Net.Sockets.SocketException)
        {
            throw new LinkException("not_running", "That app isn't running.");
        }
        catch (JsonException)
        {
            throw new LinkException("failed", "That app sent something unreadable.");
        }
    }

    internal static async Task Send(Stream stream, object message, CancellationToken stop)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message);
        await stream.WriteAsync(bytes, stop);
        await stream.WriteAsync("\n"u8.ToArray(), stop);
        await stream.FlushAsync(stop);
    }

    public static string? Text(JsonElement from, string name) =>
        from.ValueKind == JsonValueKind.Object && from.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    public static int Number(JsonElement from, string name) =>
        from.ValueKind == JsonValueKind.Object && from.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var number) && number is >= 1 and <= 1000 ? number : 0;

    /// <summary>Reads a stream a line at a time, and gives up on one that is too long.</summary>
    internal sealed class Lines(Stream stream)
    {
        private readonly byte[] _buffer = new byte[4096];
        private int _from, _to;

        public async Task<string?> Read(CancellationToken stop)
        {
            using var line = new MemoryStream();
            while (true)
            {
                if (_from == _to)
                {
                    (_from, _to) = (0, await stream.ReadAsync(_buffer, stop));
                    if (_to == 0) return null;
                }
                var end = Array.IndexOf(_buffer, (byte)'\n', _from, _to - _from);
                var count = (end < 0 ? _to : end) - _from;
                if (line.Length + count > MaxLine) return null;
                line.Write(_buffer, _from, count);
                _from += count;
                if (end < 0) continue;
                _from++;
                return Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
            }
        }
    }
}
