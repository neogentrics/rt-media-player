using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.ViewModels;

// How the visualiser draws. Calm mode follows the system until the person chooses.
public partial class MainViewModel
{
    [ObservableProperty] private int _visualStyleIndex;
    /// <summary>0 several colours, 1 the theme's.</summary>
    [ObservableProperty] private int _visualColourIndex;
    [ObservableProperty] private bool _calmVisuals;
    [ObservableProperty] private bool _visualsOnStage = true;
    /// <summary>A sound file on this computer is playing or paused, so its sound can be drawn.</summary>
    [ObservableProperty] private bool _soundToDraw;
    private bool? _calmChosen;
    private bool _restoringCalm;

    public IReadOnlyList<string> VisualStyles => [Words.T("Bars"), Words.T("Scope"), Words.T("Flow")];
    public IReadOnlyList<string> VisualColourChoices => [Words.T("Several colours"), Words.T("Match the theme")];

    private void RestoreVisuals(int style, bool? calm, bool systemCalm)
    {
        VisualStyleIndex = Math.Clamp(style, 0, 2);
        _restoringCalm = true;
        _calmChosen = calm;
        CalmVisuals = calm ?? systemCalm;
        _restoringCalm = false;
    }

    partial void OnCalmVisualsChanged(bool value)
    {
        if (!_restoringCalm) _calmChosen = value;
    }

    private void RenameVisuals()
    {
        var chosen = VisualStyleIndex;
        OnPropertyChanged(nameof(VisualStyles));
        VisualStyleIndex = -1;
        VisualStyleIndex = chosen;
        var colours = VisualColourIndex;
        OnPropertyChanged(nameof(VisualColourChoices));
        VisualColourIndex = -1;
        VisualColourIndex = colours;
    }
}
