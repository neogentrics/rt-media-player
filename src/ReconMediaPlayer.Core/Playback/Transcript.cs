using System.Globalization;
using System.Text.RegularExpressions;

namespace ReconMediaPlayer.Core.Playback;

/// <summary>One line of a transcript, and when it is said.</summary>
public sealed record Cue(TimeSpan Start, TimeSpan End, string Text);

/// <summary>
/// The words of a recording, from an SRT or WebVTT file beside it (RT Audio Studio saves
/// both). A sound file has no picture for the engine to draw subtitles on, so the player shows
/// these lines itself.
/// </summary>
public sealed partial class Transcript
{
    private const int LargestFile = 4 * 1024 * 1024;
    private readonly Cue[] _cues;

    private Transcript(Cue[] cues) => _cues = cues;

    public IReadOnlyList<Cue> Cues => _cues;

    public static bool Reads(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".srt" or ".vtt";

    /// <summary>One given with the recording, else one beside it; null when there is none.</summary>
    public static Transcript? For(string sound, IEnumerable<string> given) =>
        given.Concat(SubtitleFiles.Beside(sound)).Where(Reads).Select(Load).FirstOrDefault(t => t is not null);

    /// <summary>Null when the file can't be read or holds no lines. Never throws.</summary>
    public static Transcript? Load(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists && file.Length <= LargestFile ? Parse(File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    public static Transcript? Parse(string text)
    {
        var cues = new List<Cue>();
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var times = Times().Match(lines[i]);
            if (!times.Success) continue;
            var words = new List<string>();
            while (i + 1 < lines.Length && lines[i + 1].Trim().Length > 0)
            {
                var line = Tags().Replace(lines[++i], "")
                    .Replace("&lt;", "<").Replace("&gt;", ">").Replace("&nbsp;", " ").Replace("&amp;", "&").Trim();
                if (line.Length > 0) words.Add(line);
            }
            if (words.Count > 0) cues.Add(new Cue(At(times, 1), At(times, 5), string.Join('\n', words)));
        }
        return cues.Count == 0 ? null : new Transcript([.. cues.OrderBy(c => c.Start)]);
    }

    /// <summary>What is being said at this moment; empty between lines.</summary>
    public string LineAt(TimeSpan position)
    {
        var (low, high) = (0, _cues.Length - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (_cues[middle].Start <= position) low = middle + 1;
            else high = middle - 1;
        }
        return high >= 0 && position < _cues[high].End ? _cues[high].Text : "";
    }

    // Hours may be left out in WebVTT; SRT marks the thousandths with a comma.
    private static TimeSpan At(Match match, int group)
    {
        int Number(int at) => match.Groups[at].Success ? int.Parse(match.Groups[at].Value, CultureInfo.InvariantCulture) : 0;
        return new TimeSpan(0, Number(group), Number(group + 1), Number(group + 2), Number(group + 3));
    }

    [GeneratedRegex(@"^\s*(?:(\d{1,3}):)?(\d{1,2}):(\d{2})[.,](\d{3})\s*-->\s*(?:(\d{1,3}):)?(\d{1,2}):(\d{2})[.,](\d{3})")]
    private static partial Regex Times();

    [GeneratedRegex(@"<[^<>]*>|\{\\[^{}]*\}")]
    private static partial Regex Tags();
}
