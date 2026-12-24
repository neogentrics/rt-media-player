using System.IO.Compression;
using System.Text.Json;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.Core.Skins;

/// <summary>One thing a skin draws. Only these kinds exist; a skin is data and runs nothing.</summary>
public sealed class SkinPart
{
    public string Kind { get; set; } = "";
    /// <summary>For a button, slider or text: which of the player's own things it is.</summary>
    public string Does { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public string? Image { get; set; }
    public string? Over { get; set; }
    public string? Down { get; set; }
    /// <summary>#RRGGBB, #AARRGGBB, or a colour of the theme: @accent @onaccent @surface @text @soft.</summary>
    public string? Color { get; set; }
    public string? Fill { get; set; }
    public double Radius { get; set; }
    public double Size { get; set; }
    public string? Align { get; set; }
}

/// <summary>A skin file that can't be used; the message says why, in the person's language.</summary>
public sealed class SkinException(string message) : Exception(message);

/// <summary>A window drawn from a .reconskin file: a zip of manifest.json, layout.json and pictures.</summary>
public sealed class ReconSkin
{
    public const string Extension = ".reconskin";
    public const long MaxFile = 20 * 1024 * 1024;
    private const int MaxEntries = 100, MaxEntry = 16 * 1024 * 1024, MaxParts = 100, MaxSide = 4096;
    private const long MaxAll = 64 * 1024 * 1024, MaxPixels = 40_000_000;

    private static readonly Dictionary<string, string[]> Kinds = new()
    {
        ["panel"] = [""],
        ["picture"] = [""],
        ["cover"] = [""],
        ["screen"] = [""],
        ["visualiser"] = ["", "bars", "scope", "flow"],
        ["button"] = ["play", "stop", "previous", "next", "mute", "shuffle", "repeat", "open", "equaliser", "plain", "minimize", "close"],
        ["slider"] = ["position", "volume"],
        ["text"] = ["title", "details", "time", "position", "duration", "ticker"]
    };

    private static readonly string[] Tokens = ["@accent", "@onaccent", "@surface", "@text", "@soft"];

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, MaxDepth = 8 };

    public string Name { get; private init; } = "";
    public string Author { get; private init; } = "";
    public int Width { get; private init; }
    public int Height { get; private init; }
    public string? Background { get; private init; }
    public bool OnTop { get; private init; }
    public IReadOnlyList<SkinPart> Parts { get; private init; } = [];
    /// <summary>The pictures the skin names, as they are in the file.</summary>
    public IReadOnlyDictionary<string, byte[]> Pictures { get; private init; } = new Dictionary<string, byte[]>();

    private sealed class Manifest
    {
        public int Reconskin { get; set; }
        public string? Name { get; set; }
        public string? Author { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string? Background { get; set; }
        public bool OnTop { get; set; }
    }

    private sealed class Layout
    {
        public List<SkinPart?>? Parts { get; set; }
    }

    public static ReconSkin Load(string path)
    {
        try
        {
            if (new FileInfo(path).Length > MaxFile) throw new SkinException(Words.T("The skin file is too large."));
            using var file = File.OpenRead(path);
            return Load(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new SkinException(Words.T("The skin file could not be read."));
        }
    }

    /// <summary>Everything is read into memory; nothing is ever unpacked to disk.</summary>
    public static ReconSkin Load(Stream file)
    {
        try
        {
            using var zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            return Read(zip);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException)
        {
            throw new SkinException(Words.T("This isn't a skin file, or it is damaged."));
        }
    }

    private static ReconSkin Read(ZipArchive zip)
    {
        if (zip.Entries.Count > MaxEntries) throw new SkinException(Words.T("The skin has too many files."));
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        long all = 0;
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName;
            if (name.StartsWith('/') || name.Contains('\\') || name.Contains(':') || name.Split('/').Contains(".."))
                throw new SkinException(Words.F("The skin has a file that points outside itself: {0}", Short(name)));
            all += entry.Length;
            if (entry.Length > MaxEntry || all > MaxAll) throw new SkinException(Words.T("The skin is too large when unpacked."));
            entries[name] = entry;
        }

        var manifest = Parse<Manifest>(entries, "manifest.json");
        if (manifest.Reconskin != 1) throw new SkinException(Words.T("The skin is made for another version of the player."));
        if (manifest.Width is < 120 or > 1600 || manifest.Height is < 40 or > 1200)
            throw new SkinException(Words.T("The skin's window is too small or too large."));

        var parts = Parse<Layout>(entries, "layout.json").Parts ?? [];
        if (parts.Count > MaxParts) throw new SkinException(Words.T("The skin has too many parts."));
        var pictures = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        long pixels = 0;
        void Need(string? picture)
        {
            if (string.IsNullOrEmpty(picture) || pictures.ContainsKey(picture)) return;
            if (!entries.TryGetValue(picture, out var entry))
                throw new SkinException(Words.F("The skin is missing a picture: {0}", Short(picture)));
            var bytes = Bytes(entry);
            var (width, height) = PngSize(bytes);
            if (width is < 1 or > MaxSide || height is < 1 or > MaxSide || (pixels += (long)width * height) > MaxPixels)
                throw new SkinException(Words.F("A picture in the skin is not a PNG, or is too large: {0}", Short(picture)));
            pictures[picture] = bytes;
        }

        Need(manifest.Background);
        foreach (var part in parts)
        {
            if (part is null || !Kinds.TryGetValue(part.Kind, out var does) || !does.Contains(part.Does ?? ""))
                throw new SkinException(Words.F("The skin has a part the player doesn't know: {0}", Short($"{part?.Kind} {part?.Does}")));
            if (!(part.X >= 0 && part.Y >= 0 && part.Width > 0 && part.Height > 0
                  && part.X + part.Width <= manifest.Width && part.Y + part.Height <= manifest.Height))
                throw new SkinException(Words.F("A part of the skin is outside its window: {0}", Short($"{part.Kind} {part.Does}")));
            if (!IsColour(part.Color) || !IsColour(part.Fill)) throw new SkinException(Words.T("The skin has a colour the player can't read."));
            part.Radius = double.IsFinite(part.Radius) ? Math.Clamp(part.Radius, 0, 600) : 0;
            part.Size = double.IsFinite(part.Size) ? Math.Clamp(part.Size, 0, 96) : 0;
            Need(part.Image);
            Need(part.Over);
            Need(part.Down);
        }

        return new ReconSkin
        {
            Name = Short(manifest.Name ?? ""),
            Author = Short(manifest.Author ?? ""),
            Width = manifest.Width,
            Height = manifest.Height,
            Background = string.IsNullOrEmpty(manifest.Background) ? null : manifest.Background,
            OnTop = manifest.OnTop,
            Parts = parts!,
            Pictures = pictures
        };
    }

    private static bool IsColour(string? colour) =>
        colour is null || Tokens.Contains(colour)
        || colour.Length is 7 or 9 && colour[0] == '#' && colour.Skip(1).All(Uri.IsHexDigit);

    private static T Parse<T>(Dictionary<string, ZipArchiveEntry> entries, string name) where T : class
    {
        if (!entries.TryGetValue(name, out var entry)) throw new SkinException(Words.F("The skin is missing {0}", name));
        try
        {
            var bytes = Bytes(entry).AsSpan();
            if (bytes is [0xEF, 0xBB, 0xBF, ..]) bytes = bytes[3..];
            return JsonSerializer.Deserialize<T>(bytes, Json) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw new SkinException(Words.F("The skin's {0} can't be read.", name));
        }
    }

    // The size an entry claims is not trusted: reading stops at the limit.
    private static byte[] Bytes(ZipArchiveEntry entry)
    {
        using var from = entry.Open();
        using var into = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = from.Read(buffer)) > 0)
        {
            into.Write(buffer, 0, read);
            if (into.Length > MaxEntry) throw new SkinException(Words.T("The skin is too large when unpacked."));
        }
        return into.ToArray();
    }

    // Read from the header, so a huge picture is refused before anything decodes it.
    private static (int Width, int Height) PngSize(byte[] bytes)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (bytes.Length < 24 || !bytes.AsSpan(0, 8).SequenceEqual(signature)) return (0, 0);
        static int Big(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
        return (Big(bytes, 16), Big(bytes, 20));
    }

    private static string Short(string text)
    {
        var clean = new string(text.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return clean.Length > 80 ? clean[..80] : clean;
    }
}
