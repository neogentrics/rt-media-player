using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.App.ViewModels;

// Playing an Audio CD: what the disc page asks of the player.
public partial class MainViewModel
{
    public DiscViewModel Discs => Library.Discs;

    private void WatchDiscs()
    {
        Discs.Changed += NameDiscEntries;
        Discs.Inserted += disc =>
        {
            if (Message.Length == 0) Message = Words.F("Audio CD in the drive: {0}", Discs.Title);
        };
    }

    /// <summary>Plays the disc's tracks in place of the queue.</summary>
    public void PlayDisc(int start = 0, bool shuffle = false) => PlayEntries(Discs.Entries(), start, shuffle);

    public void QueueDisc() => QueueEntries(Discs.Entries());

    public async Task EjectDisc()
    {
        if (Discs.Disc is not { } disc) return;
        // The drive can't let go of a disc that is being read.
        if (Engine.Path is { } playing && OnDisc(disc, playing) && Engine.State is not Core.Playback.PlayerState.Stopped)
            Engine.Stop();
        if (!await Discs.Eject()) Message = Words.T("The disc couldn't be ejected.");
    }

    private static bool OnDisc(Disc disc, string path) =>
        disc.Songs.Any(s => s.Location == path) || disc.Files.Contains(path);

    // A disc track is never kept in the history: its number means something else on the next disc.
    private bool IsDiscTrack(string path) => AudioCd.Is(path) || Discs.Disc?.Songs.Any(s => s.Location == path) == true;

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
