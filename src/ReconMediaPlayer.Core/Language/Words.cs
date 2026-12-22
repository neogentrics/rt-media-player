using System.Globalization;
using System.Reflection;

namespace ReconMediaPlayer.Core.Language;

/// <summary>
/// Every word the player shows, in a table: <c>words.tsv</c>, one row for each English phrase,
/// with its Spanish, French and German beside it. The English phrase is the key, so a phrase with
/// no row is shown in English rather than not at all. Nothing here is fetched or guessed at run
/// time. A new phrase needs a row, and the tests fail until all four languages are there.
/// </summary>
public static class Words
{
    /// <summary>The saved setting for "whatever the computer uses".</summary>
    public const string Auto = "auto";

    /// <summary>The languages, in the order of the table's columns. The names are written in their own language.</summary>
    public static IReadOnlyList<(string Code, string Name)> Languages { get; } =
        [("en", "English"), ("es", "Español"), ("fr", "Français"), ("de", "Deutsch")];

    private static readonly Lazy<Dictionary<string, string[]>> Table = new(Read);

    /// <summary>The language in use now: one of the codes above.</summary>
    public static string Code { get; private set; } = "en";

    /// <summary>Raised after <see cref="Use"/> changes the language, so open windows can say their words again.</summary>
    public static event Action? Changed;

    /// <summary>Every English phrase that has a row.</summary>
    public static IReadOnlyCollection<string> Phrases => Table.Value.Keys;

    /// <summary>One phrase's row: Spanish, French, German; null when it has none.</summary>
    public static IReadOnlyList<string>? Row(string english) => Table.Value.GetValueOrDefault(english);

    /// <summary>
    /// What a saved setting stands for: a language's code, or "auto" for the computer's own, which
    /// is English when it is none of ours.
    /// </summary>
    public static string Resolve(string? setting, CultureInfo? system = null)
    {
        var wanted = string.IsNullOrWhiteSpace(setting) || setting == Auto
            ? (system ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName
            : setting;
        return Languages.Any(l => l.Code == wanted) ? wanted : "en";
    }

    /// <summary>Starts using a saved setting (a code, or "auto").</summary>
    public static void Use(string? setting)
    {
        var code = Resolve(setting);
        if (code == Code) return;
        Code = code;
        Changed?.Invoke();
    }

    /// <summary>A phrase in the language in use.</summary>
    public static string T(string english) => In(Code, english);

    /// <summary>A phrase in a given language; the English one when there is no row.</summary>
    public static string In(string code, string english)
    {
        var at = Languages.ToList().FindIndex(l => l.Code == code);
        if (at <= 0 || !Table.Value.TryGetValue(english, out var row)) return english;
        return row[at - 1];
    }

    /// <summary>A phrase with its blanks ({0}, {1}) filled in, in the language in use.</summary>
    public static string F(string english, params object?[] values) =>
        string.Format(CultureInfo.CurrentCulture, T(english), values);

    private static Dictionary<string, string[]> Read()
    {
        using var stream = typeof(Words).Assembly.GetManifestResourceStream("words.tsv")
            ?? throw new InvalidOperationException("The word table is missing from the build.");
        using var reader = new StreamReader(stream);
        var table = new Dictionary<string, string[]>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var cells = line.Split('\t');
            // A row that is not four cells wide is left out here, and the tests name it.
            if (cells.Length != Languages.Count) continue;
            table[cells[0]] = cells[1..];
        }
        return table;
    }

    /// <summary>The table's lines that are not four cells wide, for the tests.</summary>
    public static IReadOnlyList<string> BadLines()
    {
        using var stream = typeof(Words).Assembly.GetManifestResourceStream("words.tsv")!;
        using var reader = new StreamReader(stream);
        var bad = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            if (line.Split('\t').Length != Languages.Count) bad.Add(line);
        }
        return bad;
    }

    /// <summary>The English phrases that appear more than once in the file, for the tests.</summary>
    public static IReadOnlyList<string> RepeatedPhrases()
    {
        using var stream = typeof(Words).Assembly.GetManifestResourceStream("words.tsv")!;
        using var reader = new StreamReader(stream);
        var seen = new HashSet<string>();
        var repeated = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var key = line.Split('\t')[0];
            if (!seen.Add(key)) repeated.Add(key);
        }
        return repeated;
    }
}
