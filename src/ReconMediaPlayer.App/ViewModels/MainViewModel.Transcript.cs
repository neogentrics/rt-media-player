using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Queue;

namespace ReconMediaPlayer.App.ViewModels;

/// <summary>The words of a sound file, shown line by line as it plays.</summary>
public partial class MainViewModel
{
    [ObservableProperty] private string _spokenLine = "";
    private Transcript? _transcript;
    private QueueItem? _transcriptFor;
    private bool _transcriptHidden;

    public bool HasTranscript => _transcript is not null;

    /// <summary>Follows the subtitle size chosen for videos.</summary>
    public double SpokenSize => 17 * Scales[Math.Clamp(SubtitleSizeIndex, 0, Scales.Length - 1)] / 100.0;

    /// <returns>True when they are shown now.</returns>
    public bool ToggleTranscript()
    {
        _transcriptHidden = !_transcriptHidden;
        Speak();
        return !_transcriptHidden;
    }

    private void Speak() =>
        SpokenLine = _transcriptHidden || _transcript is null ? "" : _transcript.LineAt(TimeSpan.FromSeconds(PositionSeconds));

    private void ForgetTranscript()
    {
        _transcript = null;
        _transcriptFor = null;
        SpokenLine = "";
    }

    // Away from the window's thread, like the tags.
    private async void ReadTranscript(QueueItem item, IReadOnlyList<string> given)
    {
        if (given.Count == 0 && _transcriptFor == item) return;
        ForgetTranscript();
        // A track of a cue sheet starts part way through its file, where the file's times don't fit.
        if (item.Cue is not null || !MediaFiles.IsSound(item.Path) || WebAddress.Is(item.Path) || IsDiscTrack(item.Path)) return;
        _transcriptFor = item;
        var found = await Task.Run(() => Transcript.For(item.Path, given));
        if (_transcriptFor != item) return;
        _transcript = found;
        Speak();
    }
}
