using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ReconMediaPlayer.App.Updates;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.ViewModels;

// The suite's one update notice: a card when a version is ready, "Later" puts it away until the
// next start or a newer one, and a dot and a Help entry stay.
public partial class MainViewModel
{
    private string? _later;
    private bool _looking;

    public IUpdater? Updater { get; set; }

    public string VersionText => Updater?.Why is { } why ? why
        : Updater?.Version is { } version
        ? Updater.Portable ? Words.F("Version {0}, portable copy", version)
          : Updater.ByHand ? Words.F("Version {0}. New versions are downloaded by hand.", version)
          : Words.F("Version {0}", version)
        : Words.T("This copy doesn't update itself.");

    [ObservableProperty] private bool _checkUpdates = true;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReadyText), nameof(RestartText), nameof(UpdateAction))]
    private string? _readyVersion;
    [ObservableProperty] private bool _showUpdateCard;
    [ObservableProperty] private bool _updatePutOff;

    private bool ByHand => Updater?.ByHand == true;

    public string ReadyText => ByHand ? Words.F("Version {0} is out.", ReadyVersion) : Words.F("Version {0} is ready to install.", ReadyVersion);

    public string RestartText => ByHand ? Words.F("Get version {0}", ReadyVersion) : Words.F("Restart to update ({0})", ReadyVersion);

    public string UpdateAction => ByHand ? Words.T("Open the download page") : Words.T("Restart to update");

    /// <param name="asked">The person chose "Check for updates", so say what came of it.</param>
    /// <param name="here">Whoever asked will say the answer, so it isn't put on the player.</param>
    /// <returns>What came of it, or nothing when it is already being looked for.</returns>
    public async Task<string?> LookForUpdate(bool asked, bool here = false)
    {
        string? Say(string words)
        {
            if (asked && !here) Message = words;
            return words;
        }

        if (Updater?.Why is { } why) return Say(why);
        if (Updater?.Version is null) return Say(Words.T("This copy doesn't update itself."));
        if (_looking) return null;
        _looking = true;
        try
        {
            var ready = await Updater.FetchAsync();
            if (asked) _later = null;
            ReadyVersion = ready;
            UpdateNotice();
            return ready is null ? Say(Words.T("You have the newest version.")) : ReadyText;
        }
        catch (Exception)
        {
            // No connection, or nothing released yet. Only worth saying to someone who asked.
            return Say(Words.T("Couldn't check for updates."));
        }
        finally
        {
            _looking = false;
        }
    }

    [RelayCommand]
    private void Later()
    {
        _later = ReadyVersion;
        UpdateNotice();
    }

    private void UpdateNotice()
    {
        ShowUpdateCard = ReadyVersion is not null && ReadyVersion != _later;
        UpdatePutOff = ReadyVersion is not null && ReadyVersion == _later;
    }
}
