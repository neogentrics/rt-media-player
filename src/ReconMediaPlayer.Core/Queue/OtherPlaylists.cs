using System.Text;
using System.Xml;
using System.Xml.Linq;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Queue;

/// <summary>
/// PLS, XSPF and WPL playlists. Only what names the files and their titles is read; what each
/// entry may reach is decided in <see cref="M3u"/>, as for its own lists.
/// </summary>
internal static class OtherPlaylists
{
    private static readonly XNamespace Xspf = "http://xspf.org/ns/0/";

    /// <summary>Each entry's location as the list writes it, and its title if it has one.</summary>
    public static IEnumerable<(string Location, string? Title)> Read(string extension, byte[] bytes, Func<byte[], string> text)
    {
        if (extension == ".pls") return Pls(text(bytes));
        var document = Xml(bytes);
        if (extension == ".wpl")
            return document.Descendants()
                .Where(e => e.Name.LocalName == "media")
                .Select(e => (((string?)e.Attribute("src"))?.Trim() ?? "", (string?)null))
                .Where(e => e.Item1.Length > 0);
        return document.Descendants()
            .Where(e => e.Name.LocalName == "track")
            .Select(t => (Plain(Child(t, "location")), (string?)Child(t, "title")))
            .Where(e => e.Item1.Length > 0);
    }

    public static string Write(string extension, IReadOnlyList<(string Location, string Title)> entries, string name)
    {
        if (extension == ".pls")
        {
            var pls = new StringBuilder("[playlist]\r\n");
            for (var i = 0; i < entries.Count; i++)
                pls.Append($"File{i + 1}={entries[i].Location}\r\nTitle{i + 1}={entries[i].Title}\r\nLength{i + 1}=-1\r\n");
            return pls.Append($"NumberOfEntries={entries.Count}\r\nVersion=2\r\n").ToString();
        }
        if (extension == ".wpl")
        {
            var smil = new XElement("smil",
                new XElement("head", new XElement("title", Safe(name))),
                new XElement("body", new XElement("seq",
                    entries.Select(e => new XElement("media", new XAttribute("src", Safe(e.Location)))))));
            return "<?wpl version=\"1.0\"?>\r\n" + smil + "\r\n";
        }
        var xspf = new XElement(Xspf + "playlist", new XAttribute("version", "1"),
            new XElement(Xspf + "trackList", entries.Select(e => new XElement(Xspf + "track",
                new XElement(Xspf + "location", Safe(Address(e.Location))),
                new XElement(Xspf + "title", Safe(e.Title))))));
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n" + xspf + "\r\n";
    }

    private static IEnumerable<(string, string?)> Pls(string text)
    {
        var files = new SortedDictionary<int, string>();
        var titles = new Dictionary<int, string>();
        foreach (var line in text.Split('\n'))
        {
            var equals = line.IndexOf('=');
            if (equals < 0) continue;
            var key = line[..equals].Trim();
            var value = line[(equals + 1)..].Trim();
            if (value.Length == 0) continue;
            if (key.StartsWith("File", StringComparison.OrdinalIgnoreCase) && int.TryParse(key[4..], out var file))
                files[file] = value;
            else if (key.StartsWith("Title", StringComparison.OrdinalIgnoreCase) && int.TryParse(key[5..], out var title))
                titles[title] = value;
        }
        return files.Select(f => (f.Value, titles.GetValueOrDefault(f.Key)));
    }

    // A list from anyone: no document type is followed, so it can't send the reader anywhere.
    private static XDocument Xml(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            return XDocument.Load(reader);
        }
        catch (XmlException e)
        {
            throw new IOException("Not a playlist that can be read.", e);
        }
    }

    private static string Child(XElement parent, string name) =>
        parent.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim() ?? "";

    // XSPF writes locations as addresses: "a%20song.mp3" or "file:///...".
    private static string Plain(string location)
    {
        if (location.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(location, UriKind.Absolute, out var file) ? file.AbsoluteUri : location;
        return location.Contains("://") ? location : Uri.UnescapeDataString(location);
    }

    private static string Address(string location)
    {
        if (location.Contains("://")) return location;
        var parts = location.Replace(Path.DirectorySeparatorChar, '/').Split('/');
        // A drive letter keeps its colon.
        var escaped = string.Join('/', parts.Select((p, i) =>
            i == 0 && p.Length == 2 && p[1] == ':' ? p : Uri.EscapeDataString(p)));
        if (!Path.IsPathRooted(location)) return escaped;
        if (escaped.StartsWith("//", StringComparison.Ordinal)) return "file:" + escaped;
        return escaped.StartsWith('/') ? "file://" + escaped : "file:///" + escaped;
    }

    // What XML can't hold at all is left out rather than failing the save.
    private static string Safe(string text) => new(text.Where(c => XmlConvert.IsXmlChar(c) || char.IsSurrogate(c)).ToArray());
}
