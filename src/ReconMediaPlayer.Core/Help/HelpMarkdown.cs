namespace ReconMediaPlayer.Core.Help;

public enum HelpKind
{
    Title,
    Heading,
    Paragraph,
    Bullet,
    Button,
    Code
}

/// <param name="Action">For a button: what it does, by name (see <see cref="HelpMarkdown.Actions"/>).</param>
public sealed record HelpBlock(HelpKind Kind, string Text, string? Action = null);

/// <summary>
/// The small part of Markdown the help guides use: a title, headings, paragraphs, bullets, and a
/// button line, <c>[[button: Open Settings | settings]]</c>, that jumps to the thing it explains.
/// Lines between ``` fences are kept as written. Bold and code marks elsewhere are dropped.
/// </summary>
public static class HelpMarkdown
{
    /// <summary>What a button in a guide may do. A guide naming another is a mistake the tests catch.</summary>
    public static readonly IReadOnlyList<string> Actions = ["settings", "web-address", "commands", "tutorial", "open-file"];

    public static IReadOnlyList<HelpBlock> Parse(string text)
    {
        var blocks = new List<HelpBlock>();
        var paragraph = new List<string>();
        void EndParagraph()
        {
            if (paragraph.Count > 0) blocks.Add(new(HelpKind.Paragraph, Plain(string.Join(' ', paragraph))));
            paragraph.Clear();
        }
        List<string>? code = null;
        foreach (var raw in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("```"))
            {
                EndParagraph();
                if (code is null) code = [];
                else
                {
                    blocks.Add(new(HelpKind.Code, string.Join('\n', code)));
                    code = null;
                }
                continue;
            }
            if (code is not null)
            {
                code.Add(raw);
                continue;
            }
            if (line.StartsWith("<!--")) continue;
            if (line.Length == 0)
            {
                EndParagraph();
            }
            else if (line.StartsWith("[[button:") && line.EndsWith("]]"))
            {
                EndParagraph();
                var parts = line[9..^2].Split('|', 2, StringSplitOptions.TrimEntries);
                blocks.Add(new(HelpKind.Button, parts[0], parts.Length > 1 ? parts[1] : null));
            }
            else if (line.StartsWith("# "))
            {
                EndParagraph();
                blocks.Add(new(HelpKind.Title, Plain(line[2..])));
            }
            else if (line.StartsWith("## "))
            {
                EndParagraph();
                blocks.Add(new(HelpKind.Heading, Plain(line[3..])));
            }
            else if (line.StartsWith("- "))
            {
                EndParagraph();
                blocks.Add(new(HelpKind.Bullet, Plain(line[2..])));
            }
            else paragraph.Add(line);
        }
        EndParagraph();
        return blocks;
    }

    private static string Plain(string text) => text.Replace("**", "").Replace("`", "");
}
