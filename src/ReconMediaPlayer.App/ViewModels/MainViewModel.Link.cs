using CommunityToolkit.Mvvm.ComponentModel;

namespace ReconMediaPlayer.App.ViewModels;

/// <summary>Whether other Recon apps may link with this one. Kept with the other choices.</summary>
public partial class MainViewModel
{
    [ObservableProperty] private bool _appLinkOn;

    /// <summary>False where this copy cannot listen, so the choice is not offered.</summary>
    [ObservableProperty] private bool _canAppLink;
}
