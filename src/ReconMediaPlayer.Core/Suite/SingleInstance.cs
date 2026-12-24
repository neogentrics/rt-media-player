using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ReconMediaPlayer.Core.Suite;

/// <summary>
/// One player for each data folder, so for each person. A copy started while one is running
/// hands it the files it was given and closes. The running one holds a lock file, and listens on
/// a pipe only this person can open. This is not App Link: it takes file names to open, from the
/// same person, and answers nothing else.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const int Longest = 1 << 20;
    private readonly FileStream _lock;
    private readonly CancellationTokenSource _stop = new();
    private readonly List<IReadOnlyList<string>> _waiting = [];
    private Action<IReadOnlyList<string>>? _given;

    private SingleInstance(FileStream held, string pipe)
    {
        _lock = held;
        _ = Task.Run(() => Serve(pipe));
    }

    /// <summary>
    /// False when another copy is already running for this folder. True otherwise, with
    /// <paramref name="mine"/> null where no lock can be made, and the app then runs as it used to.
    /// </summary>
    public static bool Claim(string folder, out SingleInstance? mine)
    {
        mine = null;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
        try
        {
            var held = new FileStream(Path.Combine(folder, "running.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            mine = new SingleInstance(held, PipeName(folder));
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>
    /// Gives the running copy these files, or nothing, to come to the front. False when it did
    /// not take them, and this copy should then open them itself.
    /// </summary>
    public static bool HandOver(string folder, IReadOnlyList<string> paths, TimeSpan wait)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName(folder), PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            pipe.Connect((int)wait.TotalMilliseconds);
            // Windows lets only the program just started take the front; it passes that on.
            if (OperatingSystem.IsWindows()) AllowSetForegroundWindow(-1);
            using var limit = new CancellationTokenSource(wait);
            var line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(paths.Select(Full).ToArray()) + "\n");
            pipe.WriteAsync(line, limit.Token).AsTask().GetAwaiter().GetResult();
            var reply = new byte[1];
            return pipe.ReadAsync(reply, limit.Token).AsTask().GetAwaiter().GetResult() == 1 && reply[0] == (byte)'y';
        }
        catch (Exception e) when (e is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>What has arrived so far, and then each thing as it arrives. Called off the UI thread.</summary>
    public void Listen(Action<IReadOnlyList<string>> given)
    {
        lock (_waiting)
        {
            _given = given;
            foreach (var paths in _waiting) given(paths);
            _waiting.Clear();
        }
    }

    public void Dispose()
    {
        if (_stop.IsCancellationRequested) return;
        _stop.Cancel();
        _lock.Dispose();
    }

    // The folder is the person's own, so the name is theirs too. Short, for a Mac's socket paths.
    private static string PipeName(string folder) =>
        "rmp-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            Path.GetFullPath(folder) + "\n" + Environment.UserName)))[..16];

    private static string Full(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException)
        {
            return path;
        }
    }

    private async Task Serve(string name)
    {
        NamedPipeServerStream? next = null;
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                next ??= Door(name);
                await next.WaitForConnectionAsync(_stop.Token);
                await using var pipe = next;
                next = null;
                // Made before this one is let go: on Linux and a Mac, closing the last one drops
                // the callers already waiting, as when several files are opened at once.
                next = Door(name);
                await Answer(pipe);
            }
            catch (OperationCanceledException)
            {
                // Closing, or a caller that stopped talking.
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                next?.Dispose();
                next = null;
                // Not to be had; try again, without spinning.
                await Task.Delay(500);
            }
        }
        next?.Dispose();
    }

    private static NamedPipeServerStream Door(string name) => new(name, PipeDirection.InOut,
        NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private async Task Answer(NamedPipeServerStream pipe)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        if (await Read(pipe, limit.Token) is not { } paths) return;
        lock (_waiting)
        {
            if (_given is null) _waiting.Add(paths);
            else _given(paths);
        }
        await pipe.WriteAsync("y"u8.ToArray(), limit.Token);
        // Until the other end has read it and gone.
        await pipe.ReadAtLeastAsync(new byte[1], 1, throwOnEndOfStream: false, limit.Token);
    }

    // One line: a JSON list of full paths. Anything else is turned away.
    private static async Task<IReadOnlyList<string>?> Read(Stream from, CancellationToken stop)
    {
        using var line = new MemoryStream();
        var buffer = new byte[4096];
        while (line.Length <= Longest)
        {
            var read = await from.ReadAsync(buffer, stop);
            if (read == 0) return null;
            var end = Array.IndexOf(buffer, (byte)'\n', 0, read);
            line.Write(buffer, 0, end < 0 ? read : end);
            if (end < 0) continue;
            if (line.Length > Longest) return null;
            try
            {
                var paths = JsonSerializer.Deserialize<string?[]>(line.ToArray());
                return paths?.OfType<string>().Where(Path.IsPathFullyQualified).ToList();
            }
            catch (JsonException)
            {
                return null;
            }
        }
        return null;
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int process);
}
