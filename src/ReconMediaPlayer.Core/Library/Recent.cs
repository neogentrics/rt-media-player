namespace ReconMediaPlayer.Core.Library;

/// <summary>Something played lately.</summary>
public sealed record RecentEntry(string Path, string Title, string? Artist);

public static class Recent
{
    public const int Most = 40;

    /// <summary>The newest first; playing something again moves it to the front.</summary>
    public static List<RecentEntry> With(IEnumerable<RecentEntry> before, RecentEntry played) =>
        before.Where(e => !MediaLibrary.PathComparer.Equals(e.Path, played.Path)).Prepend(played).Take(Most).ToList();
}
