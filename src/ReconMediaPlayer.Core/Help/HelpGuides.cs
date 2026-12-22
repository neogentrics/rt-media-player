namespace ReconMediaPlayer.Core.Help;

/// <summary>One page of the Help Center. Guides are Markdown files named like <c>02-playlist.md</c>.</summary>
public sealed record Guide(string Id, string Title, IReadOnlyList<HelpBlock> Blocks)
{
    public string Text => string.Join(' ', Blocks.Select(b => b.Text));

    /// <summary>The number in the file name, or 0 for the home page.</summary>
    public int Number => int.TryParse(Id.Split('-')[0], out var n) ? n : 0;

    public bool Matches(IEnumerable<string> words) =>
        words.All(w => Title.Contains(w, StringComparison.OrdinalIgnoreCase) || Text.Contains(w, StringComparison.OrdinalIgnoreCase));
}

public static class HelpGuides
{
    /// <summary>The home page first (<c>00-home.md</c>), then the numbered guides in order.</summary>
    public static IReadOnlyList<Guide> Load(string folder)
    {
        if (!Directory.Exists(folder)) return [];
        return Directory.GetFiles(folder, "*.md")
            .Order(StringComparer.Ordinal)
            .Select(file =>
            {
                var blocks = HelpMarkdown.Parse(File.ReadAllText(file));
                var title = blocks.FirstOrDefault(b => b.Kind == HelpKind.Title)?.Text ?? Path.GetFileNameWithoutExtension(file);
                return new Guide(Path.GetFileNameWithoutExtension(file), title, blocks);
            })
            .ToList();
    }
}
