using System.Text.Json;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.Core.Library;

public sealed class Bookmark
{
    public double Seconds { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>What is kept about one file: where it was left, and the places the person marked.</summary>
public sealed class FileNotes
{
    public double Place { get; set; }
    public DateTime Left { get; set; }
    public List<Bookmark> Bookmarks { get; set; } = [];
}

/// <summary>A folder of numbered files: which one was playing, and the person's say on whether it is a book.</summary>
public sealed class FolderNotes
{
    public string? File { get; set; }
    public bool? IsBook { get; set; }
}

/// <summary>
/// Places and bookmarks, kept in books.json in the app's folder. Bookmarks are the person's own
/// work, so they are written as soon as they change. Places are history, and can be forgotten.
/// </summary>
public sealed class Books
{
    private const int MostPlaces = 500;
    private const long BookLengthTicks = 10 * TimeSpan.TicksPerMinute;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private sealed class Stored
    {
        public Dictionary<string, FileNotes> Files { get; set; } = [];
        public Dictionary<string, FolderNotes> Folders { get; set; } = [];
    }

    private readonly string? _file;
    private readonly Dictionary<string, FileNotes> _files = new(MediaLibrary.PathComparer);
    private readonly Dictionary<string, FolderNotes> _folders = new(MediaLibrary.PathComparer);
    private bool _changed;

    /// <param name="folder">The app's folder. None: nothing outlasts the run.</param>
    public Books(string? folder)
    {
        if (folder is null) return;
        _file = Path.Combine(folder, "books.json");
        try
        {
            if (!File.Exists(_file)) return;
            var stored = JsonSerializer.Deserialize<Stored>(File.ReadAllText(_file), Options);
            foreach (var (path, notes) in stored?.Files ?? [])
                if (notes is not null) _files[path] = notes;
            foreach (var (path, notes) in stored?.Folders ?? [])
                if (notes is not null) _folders[path] = notes;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // A damaged file is set aside rather than written over: there may be bookmarks in it.
            try { File.Move(_file, _file + ".damaged", overwrite: true); }
            catch (Exception m) when (m is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>A file long enough, or of a kind, that its place is worth keeping.</summary>
    public static bool IsLong(string path, TimeSpan length) =>
        length.Ticks >= BookLengthTicks || Path.GetExtension(path).Equals(".m4b", StringComparison.OrdinalIgnoreCase);

    public TimeSpan Place(string path) =>
        _files.TryGetValue(path, out var notes) && notes.Place > 0 ? TimeSpan.FromSeconds(notes.Place) : TimeSpan.Zero;

    /// <summary>Notes where a file is. A finished one has nothing to carry on from.</summary>
    public void Leave(string path, TimeSpan position, TimeSpan length)
    {
        var finished = length > TimeSpan.Zero && position >= length - TimeSpan.FromSeconds(Math.Min(30, length.TotalSeconds * 0.05));
        // Just started: what was kept stands, so skipping past a file doesn't lose its place.
        if (!finished && position < TimeSpan.FromSeconds(2)) return;
        var place = finished ? 0 : position.TotalSeconds;
        if (!_files.TryGetValue(path, out var notes))
        {
            if (place == 0) return;
            _files[path] = notes = new FileNotes();
        }
        if (Math.Abs(notes.Place - place) < 0.5) return;
        notes.Place = place;
        notes.Left = DateTime.UtcNow;
        _changed = true;
    }

    /// <summary>The bookmarks of a file, in the order they come.</summary>
    public IReadOnlyList<Bookmark> Bookmarks(string path) =>
        _files.TryGetValue(path, out var notes) ? notes.Bookmarks.OrderBy(b => b.Seconds).ToList() : [];

    public Bookmark Mark(string path, TimeSpan position, string name)
    {
        if (!_files.TryGetValue(path, out var notes)) _files[path] = notes = new FileNotes();
        var mark = new Bookmark { Seconds = position.TotalSeconds, Name = name };
        notes.Bookmarks.Add(mark);
        _changed = true;
        Save();
        return mark;
    }

    public void Rename(Bookmark mark, string name)
    {
        if (mark.Name == name) return;
        mark.Name = name;
        _changed = true;
    }

    public void Unmark(string path, Bookmark mark)
    {
        if (!_files.TryGetValue(path, out var notes) || !notes.Bookmarks.Remove(mark)) return;
        _changed = true;
        Save();
    }

    public FolderNotes? Folder(string folder) => _folders.GetValueOrDefault(folder);

    public void LeaveFolder(string folder, string file)
    {
        if (!_folders.TryGetValue(folder, out var notes)) _folders[folder] = notes = new FolderNotes();
        if (notes.File == file) return;
        notes.File = file;
        _changed = true;
    }

    public void SayBook(string folder, bool isBook)
    {
        if (!_folders.TryGetValue(folder, out var notes)) _folders[folder] = notes = new FolderNotes();
        notes.IsBook = isBook;
        _changed = true;
        Save();
    }

    /// <summary>Forgets every place. Bookmarks and what the person said about folders stay.</summary>
    public void ForgetPlaces()
    {
        foreach (var notes in _files.Values) notes.Place = 0;
        foreach (var notes in _folders.Values) notes.File = null;
        _changed = true;
        Save();
    }

    public void Save()
    {
        if (!_changed || _file is null) return;
        var places = _files.Where(f => f.Value.Place > 0).OrderByDescending(f => f.Value.Left).Skip(MostPlaces).Select(f => f.Value);
        foreach (var old in places.ToList()) old.Place = 0;
        var stored = new Stored
        {
            Files = _files.Where(f => f.Value.Place > 0 || f.Value.Bookmarks.Count > 0).ToDictionary(),
            Folders = _folders.Where(f => f.Value.File is not null || f.Value.IsBook is not null).ToDictionary()
        };
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var temporary = _file + ".saving";
            File.WriteAllText(temporary, JsonSerializer.Serialize(stored, Options));
            File.Move(temporary, _file, overwrite: true);
            _changed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Tried again at the next change.
        }
    }

    /// <summary>
    /// The numbered files of one folder among the queue's entries, in their order: the parts of a
    /// book, if it is one. Empty unless there are at least two and the entry is one of them.
    /// </summary>
    public static IReadOnlyList<QueueItem> Parts(IEnumerable<QueueItem> queue, QueueItem item)
    {
        if (!IsPart(item)) return [];
        var folder = Path.GetDirectoryName(item.Path);
        var parts = queue
            .Where(i => IsPart(i) && MediaLibrary.PathComparer.Equals(Path.GetDirectoryName(i.Path), folder))
            .DistinctBy(i => i.Path, MediaLibrary.PathComparer)
            .OrderBy(i => Path.GetFileName(i.Path), NaturalOrder.Instance)
            .ToList();
        return parts.Count >= 2 ? parts : [];

        static bool IsPart(QueueItem i) =>
            i.Problem == QueueProblem.None && Path.IsPathFullyQualified(i.Path)
            && Path.GetExtension(i.Path).ToLowerInvariant() is ".mp3" or ".m4a" or ".m4b" or ".aac" or ".ogg" or ".opus" or ".flac" or ".wav" or ".wma"
            && Path.GetFileNameWithoutExtension(i.Path).Any(char.IsAsciiDigit);
    }

    /// <summary>
    /// Whether numbered files look like a book rather than an album: they say so, or they are
    /// .m4b files, or they run long. The person can say otherwise.
    /// </summary>
    public static bool LooksLikeBook(IReadOnlyList<QueueItem> parts)
    {
        if (parts.Count < 2) return false;
        if (parts.Any(p => Path.GetExtension(p.Path).Equals(".m4b", StringComparison.OrdinalIgnoreCase))) return true;
        if (Says(Path.GetDirectoryName(parts[0].Path)) || parts.Any(p => Says(p.Details.Genre))) return true;
        var lengths = parts.Where(p => p.Details.Length > TimeSpan.Zero).Select(p => p.Details.Length.Ticks).ToList();
        return lengths.Count > 0 && lengths.Average() >= BookLengthTicks;

        static bool Says(string? text) => text is not null
            && new[] { "audiobook", "audio book", "spoken", "speech", "hörbuch", "audiolibro", "livre audio" }
                .Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
    }
}
