using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.Core.Skins;

/// <summary>
/// The skins to choose from: those that come with the player ("stock:name") and copies of those
/// the person added ("file:name.reconskin"), kept in the app's own folder.
/// </summary>
public sealed class SkinShelf
{
    private readonly string? _folder;
    private readonly IReadOnlyList<(string Id, string Name, Func<Stream> Open)> _stock;

    public SkinShelf(string? data, IReadOnlyList<(string Id, string Name, Func<Stream> Open)> stock)
    {
        _folder = data is null ? null : Path.Combine(data, "skins");
        _stock = stock;
    }

    public IReadOnlyList<(string Id, string Name)> All()
    {
        var found = _stock.Select(s => (s.Id, s.Name)).ToList();
        try
        {
            if (_folder is not null && Directory.Exists(_folder))
                found.AddRange(Directory.EnumerateFiles(_folder, "*" + ReconSkin.Extension)
                    .Order(StringComparer.OrdinalIgnoreCase)
                    .Select(f => ("file:" + Path.GetFileName(f), Path.GetFileNameWithoutExtension(f))));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The stock ones are still there.
        }
        return found;
    }

    public ReconSkin Load(string id)
    {
        if (_stock.FirstOrDefault(s => s.Id == id) is { Open: { } open })
        {
            using var stream = open();
            return ReconSkin.Load(stream);
        }
        return ReconSkin.Load(Copy(id) ?? throw new SkinException(Words.T("That skin isn't here any more.")));
    }

    /// <summary>Checks a skin and keeps a copy. The file the person chose is left alone.</summary>
    public string Add(string path)
    {
        ReconSkin.Load(path); // refused before anything is kept
        if (_folder is null) throw new SkinException(Words.T("The skin could not be kept."));
        var name = Path.GetFileNameWithoutExtension(path) + ReconSkin.Extension;
        try
        {
            Directory.CreateDirectory(_folder);
            var kept = Path.Combine(_folder, name);
            if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(kept), StringComparison.OrdinalIgnoreCase))
                File.Copy(path, kept, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new SkinException(Words.T("The skin could not be kept."));
        }
        return "file:" + name;
    }

    /// <summary>Deletes the player's copy of an added skin.</summary>
    public void Remove(string id)
    {
        try
        {
            if (Copy(id) is { } copy) File.Delete(copy);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It stays listed, and can be removed again.
        }
    }

    public static bool IsAdded(string id) => id.StartsWith("file:", StringComparison.Ordinal);

    // Only a plain file name in the skins folder, whatever the settings file says.
    private string? Copy(string id)
    {
        if (_folder is null || !IsAdded(id)) return null;
        var name = id[5..];
        if (name != Path.GetFileName(name) || !name.EndsWith(ReconSkin.Extension, StringComparison.OrdinalIgnoreCase)) return null;
        var path = Path.Combine(_folder, name);
        return File.Exists(path) ? path : null;
    }
}
