using System.Text;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.Core.Session;

/// <summary>
/// Everything kept from one run to the next. A later version must still read this: add new
/// values with defaults, and never rename or reuse one.
/// </summary>
public sealed class Settings
{
    public double Width { get; set; }
    public double Height { get; set; }
    public bool Maximized { get; set; }
    public double Volume { get; set; } = 80;
    public bool Muted { get; set; }
    public bool Shuffle { get; set; }
    public int Repeat { get; set; }
    public bool ShowQueue { get; set; } = true;
    public int SubtitleSize { get; set; } = 1;
    public int SubtitleColour { get; set; }
    public bool CheckUpdates { get; set; } = true;
    public bool HardwareDecoding { get; set; }

    /// <summary>Where the sound goes; empty for the computer's own choice.</summary>
    public string OutputDevice { get; set; } = "";
    public bool RememberRecent { get; set; } = true;
    public List<ReconMediaPlayer.Core.Library.RecentEntry>? Recent { get; set; }

    /// <summary>"auto" (the computer's own), or a language's code: en, es, fr, de.</summary>
    public string Language { get; set; } = "auto";
    // The tutorial: where it stopped (1 and up, 0 for not started), skipped, finished.
    public int TutorialStep { get; set; }
    public bool TutorialSkipped { get; set; }
    public bool TutorialDone { get; set; }
    public string Theme { get; set; } = "auto";

    /// <summary>"auto", "light" or "dark". Null from before the colours and the mode were separate choices.</summary>
    public string? ThemeMode { get; set; }
    public string Look { get; set; } = "Solid";
    /// <summary>"default" (the player's own), or a typeface's id from the shared list.</summary>
    public string Typeface { get; set; } = "default";
    public string Layout { get; set; } = "Library";
    // The Compact layout is narrow and tall, so it keeps a size of its own.
    public double CompactWidth { get; set; }
    public double CompactHeight { get; set; }
    /// <summary>The newest version whose What's new has been dealt with; empty before 1.8.0.</summary>
    public string SeenVersion { get; set; } = "";
    /// <summary>Empty for the plain window, or a skin's id (see Skins/SkinShelf.cs).</summary>
    public string Skin { get; set; } = "";
    /// <summary>0 bars, 1 scope, 2 flow.</summary>
    public int VisualiserStyle { get; set; }
    /// <summary>No movement in the visualiser. Null: as the system's animation setting says.</summary>
    public bool? CalmVisuals { get; set; }

    /// <summary>The player buttons in colour-safe colours.</summary>
    public bool ColourSafe { get; set; }
    /// <summary>The visualiser behind the title in the main window while a sound file plays.</summary>
    public bool VisualsOnStage { get; set; } = true;
    public bool EqualiserOn { get; set; }
    /// <summary>The equaliser for every file that has none of its own.</summary>
    public ReconMediaPlayer.Core.Sound.EqualiserChoice? Equaliser { get; set; }
    /// <summary>"off", "track" or "album".</summary>
    public string EvenVolume { get; set; } = "off";
    /// <summary>Whether other Recon apps may link with this one. Off until the person turns it on.</summary>
    public bool AppLink { get; set; }
    public SavedQueue? Queue { get; set; }
    // The playlist file the queue belongs to, and the entries that needed no saving (see
    // Queue/PlaylistFile.cs). Null in settings written before 1.4.1.
    public string? PlaylistPath { get; set; }
    public string? PlaylistStamp { get; set; }
    public List<string>? PlaylistHeld { get; set; }
}

public sealed record SavedItem(
    string Path,
    string Title,
    QueueProblem Problem,
    string? Computer,
    IReadOnlyList<string>? Lines,
    string? Written,
    string? WrittenFrom,
    string? Cue = null);

public sealed record SavedStyle(
    IReadOnlyList<string> Header,
    IReadOnlyList<string> Trailer,
    string NewLine,
    bool FinalNewLine,
    int CodePage,
    bool Mark);

/// <summary>The queue, which entry was current, and where in it.</summary>
public sealed record SavedQueue(
    List<SavedItem> Items,
    int Current,
    double Position,
    double Duration,
    SavedStyle? Style)
{
    /// <summary>Keeps all that is needed to save a loaded playlist again unchanged.</summary>
    public static SavedQueue From(PlayQueue queue, TimeSpan position, TimeSpan duration) => new(
        queue.Items
            .Select(i => new SavedItem(i.Path, i.Title, i.Problem, i.Computer, i.Lines, i.Written, i.WrittenFrom, i.Cue))
            .ToList(),
        queue.Current is null ? -1 : queue.Items.IndexOf(queue.Current),
        position.TotalSeconds,
        duration.TotalSeconds,
        queue.Style is { } s
            ? new SavedStyle(s.Header, s.Trailer, s.NewLine, s.FinalNewLine, s.Encoding.CodePage, s.Encoding.Preamble.Length > 0)
            : null);

    /// <summary>Puts it back. Nothing the entries name is looked at.</summary>
    public void RestoreTo(PlayQueue queue)
    {
        var items = Items
            .Where(i => !string.IsNullOrEmpty(i?.Path))
            .Select(i => new QueueItem(i.Path, i.Title)
            {
                Problem = i.Problem,
                Computer = i.Computer,
                Lines = i.Lines,
                Written = i.Written,
                WrittenFrom = i.WrittenFrom,
                Cue = i.Cue
            })
            .ToList();
        queue.Replace(items, Restored(Style));
        if (Current >= 0 && Current < items.Count) queue.Select(items[Current]);
    }

    private static M3uStyle? Restored(SavedStyle? style)
    {
        if (style is null) return null;
        var encoding = style.CodePage == Encoding.UTF8.CodePage
            ? new UTF8Encoding(style.Mark, true)
            : CodePagesEncodingProvider.Instance.GetEncoding(style.CodePage) ?? new UTF8Encoding(false, true);
        return new M3uStyle(style.Header, style.Trailer, style.NewLine, style.FinalNewLine, encoding);
    }
}
