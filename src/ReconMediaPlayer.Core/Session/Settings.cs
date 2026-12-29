using System.Text;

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
    public bool StartDvds { get; set; } = true;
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
    /// <summary>The visualiser in the theme's one colour. Off: several colours of its own.</summary>
    public bool VisualiserInThemeColour { get; set; }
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
}
