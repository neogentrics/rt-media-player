using System.Text.Json;

namespace ReconMediaPlayer.Core.Theming;

/// <summary>One typeface the person can choose: an id that is saved, and the family's own name.</summary>
public sealed record TypefaceChoice(string Id, string Label, string? Family, string? Folder)
{
    /// <summary>The player's own typeface, which is whatever the app was built with.</summary>
    public const string DefaultId = "default";

    public bool IsDefault => Family is null;
}

/// <summary>
/// The shared typefaces, from recon-theme's <c>fonts.json</c>. Avalonia can't read woff2, so each
/// family is the static Regular and Bold files of the "fonts-native" group, embedded in the app
/// (Assets/fonts). The list comes first from the default and then from the file, in its order.
/// </summary>
public static class Typefaces
{
    public static IReadOnlyList<TypefaceChoice> All { get; } = Read();

    public static TypefaceChoice Default => All[0];

    /// <summary>The typeface a saved id stands for; the default when it is none we have.</summary>
    public static TypefaceChoice Find(string? id) => All.FirstOrDefault(t => t.Id == id) ?? Default;

    private static List<TypefaceChoice> Read()
    {
        var list = new List<TypefaceChoice> { new(TypefaceChoice.DefaultId, "Default", null, null) };
        using var doc = JsonDocument.Parse(ReconThemes.Text("fonts.json"));
        foreach (var family in doc.RootElement.GetProperty("families").EnumerateArray())
        {
            // Only a family that has static files can be shown here: a variable font's weights aren't applied.
            var hasStatic = family.TryGetProperty("native", out var native)
                && native.EnumerateArray().Any(n => !n.GetProperty("variable").GetBoolean());
            if (!hasStatic) continue;
            var id = family.GetProperty("id").GetString()!;
            list.Add(new TypefaceChoice(id, family.GetProperty("label").GetString()!, family.GetProperty("family").GetString()!, id));
        }
        return list;
    }
}
