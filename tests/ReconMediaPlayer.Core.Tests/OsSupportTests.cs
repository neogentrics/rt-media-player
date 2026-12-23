using ReconMediaPlayer.Core.Suite;

namespace ReconMediaPlayer.Core.Tests;

public class OsSupportTests
{
    [Theory]
    [InlineData(19045, false, null)]
    [InlineData(22631, false, null)]
    [InlineData(19044, false, OsSupport.TooOld)]
    [InlineData(9600, false, OsSupport.TooOld)]
    [InlineData(26100, true, OsSupport.Server)]
    public void WindowsFromVersion22H2ThatIsNotAServer(int build, bool server, string? problem) =>
        Assert.Equal(problem, OsSupport.Problem(build, server));
}
