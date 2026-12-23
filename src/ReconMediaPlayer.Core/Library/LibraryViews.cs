using System.Globalization;

namespace ReconMediaPlayer.Core.Library;

public enum SongOrder
{
    Title,
    Artist,
    Album,
    Added,
    Year
}

/// <summary>An album, or an artist: a name and what is in it, in playing order.</summary>
/// <param name="Name">Null when the files didn't say.</param>
/// <param name="By">For an album, whose it is.</param>
public sealed record LibraryGroup(string? Name, string? By, IReadOnlyList<LibraryItem> Items);

/// <summary>The ways of looking through a library. Nothing here touches the disk.</summary>
public static class LibraryViews
{
    private static StringComparer Words => StringComparer.CurrentCultureIgnoreCase;

    public static IEnumerable<LibraryItem> Songs(IEnumerable<LibraryItem> items) => items.Where(i => !i.IsVideo);

    public static List<LibraryItem> Videos(IEnumerable<LibraryItem> items) =>
        items.Where(i => i.IsVideo).OrderBy(i => i.Title, Words).ThenBy(i => i.Path, Words).ToList();

    public static List<LibraryItem> Sorted(IEnumerable<LibraryItem> items, SongOrder order)
    {
        var sorted = order switch
        {
            SongOrder.Artist => items.OrderBy(i => Owner(i) is null).ThenBy(Owner, Words).ThenBy(i => i.Album, Words)
                .ThenBy(i => i.Disc).ThenBy(i => i.Track),
            SongOrder.Album => items.OrderBy(i => i.Album is null).ThenBy(i => i.Album, Words).ThenBy(i => i.Disc).ThenBy(i => i.Track),
            SongOrder.Added => items.OrderByDescending(i => i.Added),
            SongOrder.Year => items.OrderBy(i => i.Year == 0).ThenByDescending(i => i.Year).ThenBy(i => i.Album, Words)
                .ThenBy(i => i.Disc).ThenBy(i => i.Track),
            _ => items.OrderBy(i => i.Title, Words)
        };
        return sorted.ThenBy(i => i.Title, Words).ThenBy(i => i.Path, Words).ToList();
    }

    public static List<LibraryGroup> Albums(IEnumerable<LibraryItem> items) => Songs(items)
        // Two albums of one name by different people are two albums.
        .GroupBy(i => (Album: i.Album?.ToUpperInvariant(), By: i.Album is null ? null : Owner(i)?.ToUpperInvariant()))
        .Select(g => new LibraryGroup(g.First().Album, g.Key.Album is null ? null : Owner(g.First()), InOrder(g)))
        .OrderBy(g => g.Name is null).ThenBy(g => g.Name, Words).ThenBy(g => g.By, Words)
        .ToList();

    public static List<LibraryGroup> Artists(IEnumerable<LibraryItem> items) => Songs(items)
        .GroupBy(i => Owner(i)?.ToUpperInvariant())
        .Select(g => new LibraryGroup(Owner(g.First()), null, InOrder(g)))
        .OrderBy(g => g.Name is null).ThenBy(g => g.Name, Words)
        .ToList();

    public static List<string> Genres(IEnumerable<LibraryItem> items) =>
        items.Select(i => i.Genre).OfType<string>().Distinct(Words).Order(Words).ToList();

    public static IEnumerable<LibraryItem> OfGenre(IEnumerable<LibraryItem> items, string? genre) =>
        genre is null ? items : items.Where(i => Words.Equals(i.Genre, genre));

    /// <summary>
    /// The entries that have every word typed, in their title, artist, album, genre or file name.
    /// Capitals and accents don't matter.
    /// </summary>
    public static IEnumerable<LibraryItem> Search(IEnumerable<LibraryItem> items, string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return items;
        var compare = CultureInfo.CurrentCulture.CompareInfo;
        const CompareOptions loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        return items.Where(item =>
        {
            var said = string.Join('\n', item.Title, item.Artist, item.AlbumArtist, item.Album, item.Genre,
                Path.GetFileName(item.Path));
            return words.All(word => compare.IndexOf(said, word, loose) >= 0);
        });
    }

    // A compilation belongs to its album artist, not to each singer in turn.
    private static string? Owner(LibraryItem item) => item.AlbumArtist ?? item.Artist;

    private static List<LibraryItem> InOrder(IEnumerable<LibraryItem> items) => items
        .OrderBy(i => i.Album, Words).ThenBy(i => i.Disc).ThenBy(i => i.Track).ThenBy(i => i.Path, Words).ToList();
}
