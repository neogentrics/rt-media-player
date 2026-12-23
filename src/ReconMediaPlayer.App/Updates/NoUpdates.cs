namespace ReconMediaPlayer.App.Updates;

/// <summary>
/// For a copy already in use on a system that is no longer supported: it keeps working as it is,
/// is offered nothing newer (which might not start), and says why.
/// </summary>
public sealed class NoUpdates(string? version, string why) : IUpdater
{
    public string? Version => version;

    public string? Why => why;

    public Task<string?> FetchAsync() => Task.FromResult<string?>(null);

    public void RestartAndInstall()
    {
    }

    public bool ClosesApp => false;

    public void InstallAfterExit()
    {
    }
}
