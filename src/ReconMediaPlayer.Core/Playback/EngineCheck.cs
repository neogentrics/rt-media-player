namespace ReconMediaPlayer.Core.Playback;

/// <summary>
/// Plays a file without a window or a sound card and says whether it really decoded: how a build
/// proves that the engine it carries works (<c>--check-engine &lt;file&gt;</c>).
/// </summary>
public static class EngineCheck
{
    public static int Run(string file, TextWriter output)
    {
        try
        {
            using var engine = new PlayerEngine("--aout=dummy");
            engine.Open(file);
            for (var wait = 0; wait < 200 && engine.State != PlayerState.Failed; wait++)
            {
                var (sound, pictures) = engine.Decoded;
                // Both, when the file has both: a video that only gives sound has not played.
                var video = file.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);
                if (sound > 0 && (!video || pictures > 0))
                {
                    output.WriteLine($"Engine {engine.EngineVersion}: decoded sound {sound}, pictures {pictures}.");
                    return 0;
                }
                Thread.Sleep(100);
            }
            output.WriteLine($"Engine {engine.EngineVersion}: nothing decoded ({engine.State}).");
        }
        catch (Exception e)
        {
            output.WriteLine($"Engine did not start: {e.Message}");
        }
        return 1;
    }
}
