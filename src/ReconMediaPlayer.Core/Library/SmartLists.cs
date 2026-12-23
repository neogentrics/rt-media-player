namespace ReconMediaPlayer.Core.Library;

public enum SmartKind { RecentlyAdded, MostPlayed, NeverPlayed, Genre }

/// <summary>A list that fills itself from the library.</summary>
public sealed record SmartList(SmartKind Kind, string? Genre = null);

public static class SmartLists
{
    /// <summary>How many "recently added" and "most played" hold.</summary>
    public const int Most = 100;

    /// <summary>The three that are always there, then one for each genre the music has.</summary>
    public static List<SmartList> All(IEnumerable<LibraryItem> items) =>
    [
        new(SmartKind.RecentlyAdded), new(SmartKind.MostPlayed), new(SmartKind.NeverPlayed),
        .. LibraryViews.Genres(LibraryViews.Songs(items)).Select(g => new SmartList(SmartKind.Genre, g))
    ];

    /// <summary>Music only: videos have their own page.</summary>
    public static List<LibraryItem> Of(IEnumerable<LibraryItem> items, SmartList list)
    {
        var songs = LibraryViews.Songs(items);
        return list.Kind switch
        {
            SmartKind.RecentlyAdded => LibraryViews.Sorted(songs, SongOrder.Title)
                .OrderByDescending(i => i.Added).Take(Most).ToList(),
            SmartKind.MostPlayed => LibraryViews.Sorted(songs.Where(i => i.Plays > 0), SongOrder.Title)
                .OrderByDescending(i => i.Plays).Take(Most).ToList(),
            SmartKind.NeverPlayed => LibraryViews.Sorted(songs.Where(i => i.Plays == 0), SongOrder.Title).ToList(),
            _ => LibraryViews.Sorted(LibraryViews.OfGenre(songs, list.Genre), SongOrder.Artist).ToList()
        };
    }
}
