using System.Net;

namespace ReconMediaPlayer.TestMedia;

/// <summary>A web server on this computer only, serving one folder, counting what is asked of it.</summary>
public sealed class LocalServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly string _folder;
    private int _requests;

    public LocalServer(string folder)
    {
        _folder = folder;
        // A free port, found by trying: the listener can't pick one itself.
        for (var attempt = 0; ; attempt++)
        {
            Port = Random.Shared.Next(20000, 60000);
            try
            {
                _listener.Prefixes.Clear();
                _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
                _listener.Start();
                break;
            }
            catch (HttpListenerException) when (attempt < 20)
            {
            }
        }
        _ = Task.Run(Serve);
    }

    public int Port { get; }

    public int Requests => Volatile.Read(ref _requests);

    public string Address(string name) => $"http://127.0.0.1:{Port}/{name}";

    private async Task Serve()
    {
        while (_listener.IsListening)
        {
            try
            {
                var context = await _listener.GetContextAsync();
                Interlocked.Increment(ref _requests);
                var file = Path.Combine(_folder, Path.GetFileName(context.Request.Url!.AbsolutePath));
                if (!File.Exists(file))
                {
                    context.Response.StatusCode = 404;
                    context.Response.Close();
                    continue;
                }
                var bytes = await File.ReadAllBytesAsync(file);
                context.Response.ContentLength64 = bytes.Length;
                await context.Response.OutputStream.WriteAsync(bytes);
                context.Response.Close();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException or IOException)
            {
                // A player closing its end, or the test finishing.
            }
        }
    }

    public void Dispose() => _listener.Close();
}
