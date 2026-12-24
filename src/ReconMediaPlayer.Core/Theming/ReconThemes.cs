using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ReconMediaPlayer.Core.Theming;

/// <summary>The colour tokens in force on one surface.</summary>
public sealed class Palette(IReadOnlyDictionary<string, string> tokens)
{
    public bool Dark => tokens.GetValueOrDefault("color-scheme") == "dark";

    /// <summary>The first of these tokens that is a colour.</summary>
    public Rgba Colour(params string[] names)
    {
        foreach (var name in names)
            if (Rgba.TryParse(Value(name), out var colour)) return colour;
        throw new InvalidDataException($"The theme has no colour {string.Join(" or ", names)}.");
    }

    /// <summary>A colour or a linear gradient. Null for anything else, such as a radial one.</summary>
    public Fill? Fill(string name)
    {
        var value = Value(name);
        if (Rgba.TryParse(value, out var colour)) return Theming.Fill.Solid(colour);
        if (!value.StartsWith("linear-gradient(", StringComparison.Ordinal) || !value.EndsWith(')')) return null;

        var parts = SplitAtCommas(value["linear-gradient(".Length..^1]);
        var angle = 180.0;
        if (parts.Count > 0 && parts[0].EndsWith("deg", StringComparison.Ordinal))
        {
            angle = double.Parse(parts[0][..^3], CultureInfo.InvariantCulture);
            parts.RemoveAt(0);
        }
        var stops = new List<(Rgba Colour, double? Offset)>();
        foreach (var part in parts)
        {
            var space = part.LastIndexOf(' ');
            double? offset = null;
            var text = part;
            if (space > 0 && part.EndsWith('%'))
            {
                offset = double.Parse(part[(space + 1)..^1], CultureInfo.InvariantCulture) / 100;
                text = part[..space];
            }
            if (!Rgba.TryParse(text, out var stop)) return null;
            stops.Add((stop, offset));
        }
        if (stops.Count == 0) return null;
        // CSS spreads the stops that give no place evenly.
        return new Fill(angle, stops
            .Select((s, i) => new Stop(s.Colour, s.Offset ?? (stops.Count == 1 ? 0 : (double)i / (stops.Count - 1))))
            .ToList());
    }

    private string Value(string name)
    {
        var value = tokens.GetValueOrDefault(name, "").Trim();
        // "var(--chrome)" stands for another token.
        for (var i = 0; i < 5 && value.StartsWith("var(--", StringComparison.Ordinal) && value.EndsWith(')'); i++)
            value = tokens.GetValueOrDefault(value[6..^1], "").Trim();
        return value;
    }

    private static List<string> SplitAtCommas(string text)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')') depth--;
            else if (text[i] == ',' && depth == 0)
            {
                parts.Add(text[start..i].Trim());
                start = i + 1;
            }
        }
        parts.Add(text[start..].Trim());
        return parts;
    }
}

/// <param name="Flat">Takes neither Metallic nor Glass.</param>
/// <param name="Page">For the stage, pop-ups and the command list.</param>
/// <param name="Panel">For the bars and the side panel, which may be dark under a light page.</param>
public sealed record Theme(
    string Id,
    string Label,
    bool Flat,
    IReadOnlyList<string> Aliases,
    Palette Page,
    Palette Panel,
    string Group = "");

/// <summary>A heading in the theme list.</summary>
public sealed record ThemeGroup(string Id, string Label);

/// <summary>
/// The shared Recon themes, read from the pinned copy of recon-theme's own files in
/// Theming/recon (see scripts/theme-sync.mjs).
/// </summary>
public static partial class ReconThemes
{
    private static readonly Lazy<IReadOnlyList<Theme>> Loaded = new(() => Read(Text("theme.css"), Text("themes.json")));

    public static IReadOnlyList<Theme> All => Loaded.Value;

    /// <summary>The headings the themes are listed under, in order.</summary>
    public static IReadOnlyList<ThemeGroup> Groups { get; } = JsonDocument.Parse(Text("themes.json")).RootElement.GetProperty("groups")
        .EnumerateArray().Select(g => new ThemeGroup(g.GetProperty("id").GetString()!, g.GetProperty("label").GetString()!)).ToList();

    /// <summary>The theme saved under this name, or null for Auto and anything unknown.</summary>
    public static Theme? Find(string? id) =>
        All.FirstOrDefault(t => t.Id == id) ?? All.FirstOrDefault(t => id is not null && t.Aliases.Contains(id));

    /// <summary>The copied file of that name.</summary>
    public static string Text(string name)
    {
        using var stream = typeof(ReconThemes).Assembly.GetManifestResourceStream("recon." + name)
            ?? throw new InvalidOperationException($"{name} is not in the app.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n");
    }

    private static List<Theme> Read(string css, string list)
    {
        var shared = new Dictionary<string, string>();
        var page = new Dictionary<string, Dictionary<string, string>>();
        var panel = new Dictionary<string, Dictionary<string, string>>();
        foreach (Match block in Block().Matches(Comment().Replace(css, "")))
        {
            var selector = block.Groups[1].Value.Trim();
            Dictionary<string, string> target;
            if (selector == ":root") target = shared;
            else if (ThemeSelector().Match(selector) is { Success: true } match)
            {
                var set = match.Groups[2].Success ? panel : page;
                if (!set.TryGetValue(match.Groups[1].Value, out target!)) set[match.Groups[1].Value] = target = [];
            }
            else continue;

            foreach (var declaration in block.Groups[2].Value.Split(';'))
            {
                var colon = declaration.IndexOf(':');
                if (colon < 0) continue;
                var name = declaration[..colon].Trim().TrimStart('-');
                target[name] = declaration[(colon + 1)..].Trim();
            }
        }

        using var json = JsonDocument.Parse(list);
        return json.RootElement.GetProperty("themes").EnumerateArray().Select(entry =>
        {
            var id = entry.GetProperty("id").GetString()!;
            var tokens = Merge(shared, page.GetValueOrDefault(id));
            return new Theme(
                id,
                entry.GetProperty("label").GetString()!,
                entry.GetProperty("flat").GetBoolean(),
                entry.GetProperty("aliases").EnumerateArray().Select(a => a.GetString()!).ToList(),
                new Palette(tokens),
                new Palette(Merge(tokens, panel.GetValueOrDefault(id))),
                entry.GetProperty("group").GetString()!);
        }).ToList();
    }

    private static Dictionary<string, string> Merge(Dictionary<string, string> under, Dictionary<string, string>? over)
    {
        var result = new Dictionary<string, string>(under);
        foreach (var (name, value) in over ?? []) result[name] = value;
        return result;
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"([^{}]+)\{([^{}]*)\}")]
    private static partial Regex Block();

    [GeneratedRegex(@"^:root\[data-theme=""([a-z0-9-]+)""\](\s+:is\(\.toolbar, \.tabstrip, \.sidebar\))?$")]
    private static partial Regex ThemeSelector();
}
