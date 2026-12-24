using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.Core.Help;

public sealed record TutorialStep(string Title, string Text, bool Practice = false);

/// <summary>
/// The hands-on tour. It is offered once, on the first start, and also to anyone who updates from
/// a version that had none (they have never finished it). It can be skipped, resumed where it
/// stopped, and played again from the Help menu.
/// </summary>
public static class Tutorial
{
    public static IReadOnlyList<TutorialStep> Steps { get; } =
    [
        new("Play a sound",
            "Press the button below to play a short practice sound. To play your own, use File, Open file (Ctrl+O), or drop a file on the window.",
            Practice: true),
        new("Pause, and move about",
            "Press Space to pause and play. Drag the bar along the bottom to jump to another place. The Left and Right arrow keys skip 5 seconds."),
        new("The playlist",
            "Open several files at once, or use File, Add files to the playlist, to make a playlist. Double-click one to play it, and use File, Save the playlist to keep it."),
        new("Videos and subtitles",
            "Playing a video? Press V to turn subtitles on or off, and use File, Load subtitle file for one that isn't found by itself. B changes the sound track."),
        new("Make it yours",
            "The View menu changes the layout, the theme and the look. Preferences (Ctrl+,) holds the rest, such as the size and colour of subtitles."),
        new("Find anything",
            "Ctrl+K lists every command by name, so you never need to remember where something is. Help, Help Center (F1) has guides, and Help, Tutorial plays this tour again.")
    ];

    /// <summary>On the first start, or after updating from a version with no tour, if it was never started, skipped or finished.</summary>
    public static bool ShouldOffer(Settings settings) => !settings.TutorialDone && !settings.TutorialSkipped && settings.TutorialStep == 0;

    /// <summary>The step to show now (counted from 0): where it stopped, or the first.</summary>
    public static int Resume(Settings settings) =>
        settings.TutorialDone ? 0 : Math.Clamp(settings.TutorialStep - 1, 0, Steps.Count - 1);

    public static void Go(Settings settings, int step) => settings.TutorialStep = Math.Clamp(step, 0, Steps.Count - 1) + 1;

    public static void Skip(Settings settings) => settings.TutorialSkipped = true;

    public static void Finish(Settings settings)
    {
        settings.TutorialDone = true;
        settings.TutorialStep = 0;
    }
}
