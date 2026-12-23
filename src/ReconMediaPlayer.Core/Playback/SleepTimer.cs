namespace ReconMediaPlayer.Core.Playback;

public enum SleepChoice
{
    Off,
    Minutes15,
    Minutes30,
    Minutes60,
    EndOfChapter
}

/// <summary>
/// Counts down to stopping, fading the sound out over the last seconds. It only does the
/// sums: the player asks it how loud to be and whether the time has come.
/// </summary>
public sealed class SleepTimer
{
    public static readonly TimeSpan Fading = TimeSpan.FromSeconds(10);

    private DateTime _end;

    public SleepChoice Choice { get; private set; }

    public void Set(SleepChoice choice, DateTime now)
    {
        Choice = choice;
        _end = now + choice switch
        {
            SleepChoice.Minutes15 => TimeSpan.FromMinutes(15),
            SleepChoice.Minutes30 => TimeSpan.FromMinutes(30),
            SleepChoice.Minutes60 => TimeSpan.FromMinutes(60),
            _ => TimeSpan.Zero
        };
    }

    /// <summary>Time to go, or null when off or when the chapter's end decides and isn't known.</summary>
    public TimeSpan? Left(DateTime now, TimeSpan? chapterLeft) => Choice switch
    {
        SleepChoice.Off => null,
        SleepChoice.EndOfChapter => chapterLeft,
        _ => _end - now
    };

    /// <summary>How loud to be, from 1 down to 0, and whether to stop now.</summary>
    public (double Level, bool Stop) Tick(DateTime now, TimeSpan? chapterLeft)
    {
        if (Left(now, chapterLeft) is not { } left) return (1, false);
        if (left <= TimeSpan.FromMilliseconds(300)) return (0, true);
        return (Math.Min(1, left / Fading), false);
    }
}
