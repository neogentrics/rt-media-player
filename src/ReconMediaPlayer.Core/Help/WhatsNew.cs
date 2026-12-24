using System.Text.RegularExpressions;

namespace ReconMediaPlayer.Core.Help;

/// <summary>A run of words: "text", "strong", "em" or "code".</summary>
public sealed record NotePart(string Kind, string Words);

/// <summary>"p", "h2" to "h4" with <paramref name="Parts"/>, or "ul" and "ol" with <paramref name="Items"/>.</summary>
public sealed record NoteBlock(string Type, IReadOnlyList<NotePart> Parts, IReadOnlyList<IReadOnlyList<NotePart>> Items);

public sealed record NotePoint(string Title, string Text);

/// <summary>One version as the window shows it. <paramref name="Points"/> are its "In short" list.</summary>
public sealed record ReleaseEntry(string Version, string Lead, IReadOnlyList<NotePoint> Points, IReadOnlyList<NoteBlock> Blocks);

/// <summary>What to show (null for no window), and the version to keep as last seen (null to leave it).</summary>
public sealed record WhatsNewDue(IReadOnlyList<ReleaseEntry>? Entries, string? Remember);

/// <summary>
/// The release notes the app carries, its CHANGELOG.md, and the rule for when the What's new
/// window opens. The same as recon-core's whats-new-notes (v0.10.0), which is JavaScript.
/// </summary>
public static partial class WhatsNew
{
    public static WhatsNewDue Due(string changelog, string current, string seen, bool fresh, bool onStart = true, int most = 4)
    {
        if (!Version().IsMatch(current)) return new(null, null);
        // Asked for from Help or About: this version's notes, and nothing changes.
        if (!onStart) return new(Since(changelog, "", current, most), null);
        // An older copy than the one last run: nothing is new, and nothing is forgotten.
        if (seen == current || (seen.Length > 0 && Older(current, seen))) return new(null, null);
        // A first run is not an update.
        var entries = fresh && seen.Length == 0 ? null : Since(changelog, seen, current, most);
        return new(entries is { Count: > 0 } ? entries : null, current);
    }

    /// <summary>
    /// Every released version after <paramref name="seen"/> up to <paramref name="current"/>, newest first.
    /// When what was seen isn't known, only the current one.
    /// </summary>
    public static IReadOnlyList<ReleaseEntry> Since(string changelog, string seen, string current, int most = 4)
    {
        var known = Sections(changelog);
        var wanted = known.Where(s => Version().IsMatch(seen)
            ? Older(seen, s.Version) && !Older(current, s.Version)
            : s.Version == current).ToList();
        wanted.Sort((a, b) => Older(a.Version, b.Version) ? 1 : Older(b.Version, a.Version) ? -1 : 0);
        return wanted.Take(most).Select(s => Entry(s.Version, s.Lines)).ToList();
    }

    /// <summary>Is <paramref name="a"/> before <paramref name="b"/>? A test build is before its release.</summary>
    public static bool Older(string a, string b)
    {
        var (x, xPre) = Read(a);
        var (y, yPre) = Read(b);
        for (var i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            var difference = (i < x.Length ? x[i] : 0) - (i < y.Length ? y[i] : 0);
            if (difference != 0) return difference < 0;
        }

        if (xPre.Length == 0 || yPre.Length == 0) return xPre.Length > 0 && yPre.Length == 0;
        for (var i = 0; i < Math.Max(xPre.Length, yPre.Length); i++)
        {
            if (i >= xPre.Length || i >= yPre.Length) return i >= xPre.Length;
            var (p, q) = (xPre[i], yPre[i]);
            if (p == q) continue;
            var pNumber = long.TryParse(p, out var pn);
            var qNumber = long.TryParse(q, out var qn);
            if (pNumber && qNumber) return pn < qn;
            return pNumber != qNumber ? pNumber : string.CompareOrdinal(p, q) < 0;
        }

        return false;
    }

    private static (long[] Numbers, string[] Pre) Read(string version)
    {
        var match = Parts().Match(version.Trim());
        if (!match.Success) return ([0], []);
        return (match.Groups[1].Value.Split('.').Select(n => long.TryParse(n, out var v) ? v : 0).ToArray(),
            match.Groups[2].Success ? match.Groups[2].Value.Split('.') : []);
    }

    private static List<(string Version, List<string> Lines)> Sections(string changelog)
    {
        var found = new List<(string Version, List<string> Lines)>();
        List<string>? now = null;
        foreach (var line in changelog.Replace("\r\n", "\n").Split('\n'))
        {
            if (Section().Match(line) is { Success: true } heading)
            {
                var version = heading.Groups[1].Value;
                now = Version().IsMatch(version) ? [] : null;      // "Unreleased" is not a version
                if (now is not null) found.Add((version, now));
            }
            // The links at the foot of the file are not notes.
            else if (now is not null && !FootLink().IsMatch(line)) now.Add(line);
        }

        return found;
    }

    private static ReleaseEntry Entry(string version, List<string> raw)
    {
        var lines = Flatten(raw);
        var points = new List<NotePoint>();
        var at = lines.FindIndex(l => InShort().IsMatch(l));
        if (at >= 0)
        {
            var end = lines.FindIndex(at + 1, l => SubHeading().IsMatch(l));
            if (end < 0) end = lines.Count;
            foreach (var item in Parse(lines.GetRange(at + 1, end - at - 1)).SelectMany(b => b.Items))
            {
                var strong = item.Count > 0 && item[0].Kind == "strong";
                points.Add(new NotePoint(strong ? item[0].Words : "",
                    string.Concat(item.Skip(strong ? 1 : 0).Select(p => p.Words)).Trim()));
            }

            lines.RemoveRange(at, end - at);
        }

        var blocks = Parse(lines);
        var opening = blocks.FirstOrDefault(b => b.Type == "p");
        return new ReleaseEntry(version, opening is null ? "" : string.Concat(opening.Parts.Select(p => p.Words)), points, blocks);
    }

    // A list item's or a paragraph's wrapped lines joined to it; links shown as their words.
    private static List<string> Flatten(List<string> lines)
    {
        var joined = new List<string>();
        foreach (var line in lines)
        {
            var last = joined.Count > 0 ? joined[^1] : "";
            var wrapsItem = Indented().IsMatch(line) && ListStart().IsMatch(last);
            var wrapsParagraph = line.Length > 0 && !char.IsWhiteSpace(line[0])
                && last.Length > 0 && !char.IsWhiteSpace(last[0]) && !Marked().IsMatch(last) && !Marked().IsMatch(line);
            if (wrapsItem || wrapsParagraph) joined[^1] += " " + line.Trim();
            else joined.Add(line);
        }

        return joined.Select(l => Link().Replace(l, "$1")).ToList();
    }

    private static List<NoteBlock> Parse(IEnumerable<string> lines)
    {
        var blocks = new List<NoteBlock>();
        List<IReadOnlyList<NotePart>>? list = null;
        var listType = "";
        foreach (var line in lines)
        {
            if (Item().Match(line) is { Success: true } item)
            {
                var type = item.Groups[1].Success ? "ol" : "ul";
                if (list is null || listType != type)
                {
                    list = [];
                    listType = type;
                    blocks.Add(new NoteBlock(type, [], list));
                }

                list.Add(Inline(item.Groups[2].Value));
                continue;
            }

            list = null;
            if (Heading().Match(line) is { Success: true } heading)
                blocks.Add(new NoteBlock($"h{heading.Groups[1].Length + 1}", Inline(heading.Groups[2].Value), []));
            else if (line.Trim().Length > 0) blocks.Add(new NoteBlock("p", Inline(line), []));
        }

        return blocks;
    }

    private static List<NotePart> Inline(string text) => Marks().Split(text).Where(p => p.Length > 0).Select(p =>
        p.Length > 4 && p.StartsWith("**") && p.EndsWith("**") ? new NotePart("strong", p[2..^2])
        : p.Length > 2 && p[0] == '*' && p[^1] == '*' ? new NotePart("em", p[1..^1])
        : p.Length > 2 && p[0] == '`' && p[^1] == '`' ? new NotePart("code", p[1..^1])
        : new NotePart("text", p)).ToList();

    [GeneratedRegex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$")]
    private static partial Regex Version();

    [GeneratedRegex(@"^v?(\d+(?:\.\d+)*)(?:-([0-9A-Za-z.-]+))?")]
    private static partial Regex Parts();

    [GeneratedRegex(@"^## \[([^\]]+)\]")]
    private static partial Regex Section();

    [GeneratedRegex(@"^\[[^\]]+\]:\s")]
    private static partial Regex FootLink();

    [GeneratedRegex(@"^### In short\s*$")]
    private static partial Regex InShort();

    [GeneratedRegex("^#{2,3} ")]
    private static partial Regex SubHeading();

    [GeneratedRegex(@"^\s+\S")]
    private static partial Regex Indented();

    [GeneratedRegex(@"^([-*] |\d+\. )")]
    private static partial Regex ListStart();

    [GeneratedRegex(@"^(#|[-*] |\d+\. )")]
    private static partial Regex Marked();

    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"^(?:[-*] |(\d+)\. )(.*)$")]
    private static partial Regex Item();

    [GeneratedRegex("^(#{1,3}) (.*)$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"(\*\*[^*]+\*\*|\*[^*]+\*|`[^`]+`)")]
    private static partial Regex Marks();
}
