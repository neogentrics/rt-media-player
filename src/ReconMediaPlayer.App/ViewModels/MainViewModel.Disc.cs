using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Queue;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App.ViewModels;

// Playing an Audio CD: what the disc page asks of the player.
public partial class MainViewModel
{
    public DiscViewModel Discs => Library.Discs;

    private void WatchDiscs()
    {
        Discs.Changed += NameDiscEntries;
        Discs.DvdInserted += () =>
        {
            NameDiscEntries();
            if (LayoutIndex == (int)PlayerLayout.Library)
            {
                if (!IsPlaying && Library.Page is LibraryPageKind.None or LibraryPageKind.Home) Library.Page = LibraryPageKind.Discs;
            }
            else if (Message.Length == 0) Message = Words.T("A DVD was put in.");
        };
        Discs.Inserted += _ =>
        {
            // In the Library the disc's page comes up, unless something else is being done.
            if (LayoutIndex == (int)PlayerLayout.Library)
            {
                if (!IsPlaying && Library.Page is LibraryPageKind.None or LibraryPageKind.Home) Library.Page = LibraryPageKind.Discs;
            }
            else if (Message.Length == 0) Message = Words.T("An Audio CD was put in.");
        };
    }

    /// <summary>Plays the disc's tracks in place of the queue.</summary>
    public void PlayDisc(int start = 0, bool shuffle = false) => PlayEntries(Discs.Entries(), start, shuffle);

    public void QueueDisc() => QueueEntries(Discs.CanPlayDvd && Discs.DvdEntry() is { } video ? [video] : Discs.Entries());

    /// <summary>Plays the DVD's main video, or the one named, in place of the queue.</summary>
    public void PlayDvd(int? title = null)
    {
        if (Discs.DvdEntry(title) is { } video) PlayEntries([video]);
    }

    public async Task EjectDisc(string? drive = null)
    {
        if ((drive ?? Discs.Current) is not { } at) return;
        // The drive can't let go of a disc that is being read.
        if (Engine.Path is { } playing && Engine.State is not Core.Playback.PlayerState.Stopped &&
            (Discs.Disc is { } disc && disc.Drive == at && OnDisc(disc, playing) ||
             Discs.FolderOf(at) is { } folder && DvdAddress.TryParse(playing, out var root, out _) &&
             string.Equals(System.IO.Path.TrimEndingDirectorySeparator(root), System.IO.Path.TrimEndingDirectorySeparator(folder), StringComparison.OrdinalIgnoreCase) ||
             Discs.FolderOf(at) is { } under && playing.StartsWith(System.IO.Path.TrimEndingDirectorySeparator(under) + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            Engine.Stop();
        if (!await Discs.Eject(at)) Message = Words.T("The disc couldn't be ejected.");
    }

    private static bool OnDisc(Disc disc, string path) =>
        disc.Songs.Any(s => s.Location == path) || disc.Files.Contains(path);

    // A disc track is never kept in the history: its number means something else on the next disc.
    private bool IsDiscTrack(string path) => DiscAddress.Is(path) || Discs.Disc?.Songs.Any(s => s.Location == path) == true;

    // Entries already in the queue, from last time or before the names arrived, take the disc's names.
    private void NameDiscEntries()
    {
        foreach (var item in Queue.Items)
        {
            if (Discs.DetailsOf(item.Path) is not { } details) continue;
            item.Details = details;
            if (item == _shown) ShowDisc(details);
        }
    }

    private void ShowDisc(TrackDetails details)
    {
        Title = details.Title!;
        Details = string.Join(" — ", new[] { details.Artist, details.Album }.OfType<string>());
    }
}
