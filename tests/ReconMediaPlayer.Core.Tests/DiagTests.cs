using System.Net;

namespace ReconMediaPlayer.Core.Tests;

public class DiagTests
{
    [Fact]
    public void AListenerThatFailedToStartCannotBeUsedAgain()
    {
        using var taken = new HttpListener();
        taken.Prefixes.Add("http://127.0.0.1:47999/");
        taken.Start();
        var second = new HttpListener();
        second.Prefixes.Add("http://127.0.0.1:47999/");
        Assert.Throws<HttpListenerException>(second.Start);
        Assert.Throws<ObjectDisposedException>(second.Prefixes.Clear);
    }
}
