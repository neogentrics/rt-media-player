using CommunityToolkit.Mvvm.ComponentModel;

namespace ReconMediaPlayer.App.ViewModels;

// Which skin is worn. The window does the wearing.
public partial class MainViewModel
{
    /// <summary>Empty for the plain window.</summary>
    [ObservableProperty] private string _skinChoice = "";

    [ObservableProperty] private IReadOnlyList<(string Id, string Name)> _skinChoices = [];

    public IReadOnlyList<string> SkinNames => SkinChoices.Select(s => s.Name).ToList();

    public int SkinIndex
    {
        get => Math.Max(0, SkinChoices.ToList().FindIndex(s => s.Id == SkinChoice));
        set
        {
            if (value >= 0 && value < SkinChoices.Count) SkinChoice = SkinChoices[value].Id;
        }
    }

    public bool CanRemoveSkin => Core.Skins.SkinShelf.IsAdded(SkinChoice);

    partial void OnSkinChoiceChanged(string value)
    {
        OnPropertyChanged(nameof(SkinIndex));
        OnPropertyChanged(nameof(CanRemoveSkin));
    }

    partial void OnSkinChoicesChanged(IReadOnlyList<(string Id, string Name)> value)
    {
        OnPropertyChanged(nameof(SkinNames));
        OnPropertyChanged(nameof(SkinIndex));
    }
}
