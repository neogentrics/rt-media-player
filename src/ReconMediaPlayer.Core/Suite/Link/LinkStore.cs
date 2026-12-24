using System.Security.Cryptography;
using System.Text.Json;

namespace ReconMediaPlayer.Core.Suite.Link;

/// <summary>An app linked with this one: the name it gave, and the key both keep.</summary>
public sealed record Link(string Name, string Key);

/// <summary>
/// The saved links, locked with a key the system keeps (<see cref="IKeySafe"/>). Without one
/// they are held in memory only. A key is never written to a file as it is.
/// </summary>
public sealed class LinkStore(string dataFolder, IKeySafe? safe)
{
    private const int Nonce = 12, Tag = 16;

    private readonly string _file = Path.Combine(dataFolder, "links.dat");
    private readonly object _lock = new();
    private Dictionary<string, Link>? _links;
    private byte[]? _key;

    /// <summary>False when links will be forgotten as the app closes.</summary>
    public bool Lasting
    {
        get
        {
            lock (_lock)
            {
                Load();
                return _key is not null;
            }
        }
    }

    public IReadOnlyDictionary<string, Link> All()
    {
        lock (_lock) return new Dictionary<string, Link>(Load());
    }

    public Link? Get(string id)
    {
        lock (_lock) return Load().GetValueOrDefault(id);
    }

    public void Set(string id, Link link)
    {
        lock (_lock)
        {
            Load()[id] = link;
            Save();
        }
    }

    public bool Remove(string id)
    {
        lock (_lock)
        {
            if (!Load().Remove(id)) return false;
            Save();
            return true;
        }
    }

    private Dictionary<string, Link> Load()
    {
        if (_links is not null) return _links;
        _links = [];
        _key = AesGcm.IsSupported ? safe?.Key() : null;
        if (_key is null) return _links;
        try
        {
            if (!File.Exists(_file)) return _links;
            var locked = File.ReadAllBytes(_file);
            if (locked.Length < Nonce + Tag) return _links;
            var plain = new byte[locked.Length - Nonce - Tag];
            using var aes = new AesGcm(_key, Tag);
            aes.Decrypt(locked.AsSpan(0, Nonce), locked.AsSpan(Nonce + Tag), locked.AsSpan(Nonce, Tag), plain);
            foreach (var (id, link) in JsonSerializer.Deserialize<Dictionary<string, Link>>(plain) ?? [])
                if (LinkWire.ValidId(id) && link is { Name: not null, Key: not null }) _links[id] = link;
        }
        // Damaged, or locked with a key that is gone: the apps are linked again.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        {
        }
        return _links;
    }

    private void Save()
    {
        if (_key is null) return;
        var plain = JsonSerializer.SerializeToUtf8Bytes(_links);
        var locked = new byte[Nonce + Tag + plain.Length];
        RandomNumberGenerator.Fill(locked.AsSpan(0, Nonce));
        using (var aes = new AesGcm(_key, Tag))
            aes.Encrypt(locked.AsSpan(0, Nonce), plain, locked.AsSpan(Nonce + Tag), locked.AsSpan(Nonce, Tag));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllBytes(_file + ".tmp", locked);
            File.Move(_file + ".tmp", _file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
