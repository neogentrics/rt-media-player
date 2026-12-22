namespace ReconMediaPlayer.Core.Playback;

/// <summary>Where a Mac keeps the engine: inside VLC.app, in either Applications folder.</summary>
public static class MacVlc
{
    /// <summary>The first VLC.app/Contents/MacOS with a lib folder, or null.</summary>
    public static string? Find(params string[] applications) => applications
        .Select(folder => Path.Combine(folder, "VLC.app", "Contents", "MacOS"))
        .FirstOrDefault(macOs => Directory.Exists(Path.Combine(macOs, "lib")));
}
