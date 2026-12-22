using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.App.ViewModels;

// The typeface: "Default", then the shared families, each by its own name (a name is not translated).
public partial class MainViewModel
{
    [ObservableProperty] private IReadOnlyList<string> _typefaceChoices = TypefaceNames();

    [ObservableProperty] private int _typefaceIndex;

    /// <summary>The one chosen, so it can be saved and drawn.</summary>
    public TypefaceChoice Typeface => Typefaces.All[Math.Clamp(TypefaceIndex, 0, Typefaces.All.Count - 1)];

    private static IReadOnlyList<string> TypefaceNames() =>
        Typefaces.All.Select(t => t.IsDefault ? Words.T("Default") : t.Label).ToList();
}
