namespace ReconMediaPlayer.Core.Playback;

/// <summary>A named place a file starts a new part at.</summary>
public sealed record Chapter(string Title, TimeSpan Start);

public static class Chapters
{
    /// <summary>The chapter playing at a time, or -1 before the first.</summary>
    public static int At(IReadOnlyList<Chapter> chapters, TimeSpan position)
    {
        var found = -1;
        for (var i = 0; i < chapters.Count; i++)
            if (chapters[i].Start <= position + TimeSpan.FromMilliseconds(200)) found = i;
        return found;
    }
}
