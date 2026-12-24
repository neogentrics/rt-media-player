using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;

namespace ReconMediaPlayer.App.ViewModels;

// The language: the saved setting, the picker's choices, and saying the lists again in a new one.
public partial class MainViewModel
{
    /// <summary>"auto", or a language's code. What is saved.</summary>
    [ObservableProperty] private string _languageSetting = Words.Auto;

    /// <summary>"Automatic", then each language by its own name.</summary>
    public IReadOnlyList<string> LanguageChoices =>
        [Words.T("Automatic (follow the computer)"), .. Words.Languages.Select(l => l.Name)];

    /// <summary>The picker's place: 0 is Automatic, then the languages in the table's order.</summary>
    public int LanguageIndex
    {
        get => LanguageSetting == Words.Auto ? 0 : Math.Max(0, Words.Languages.ToList().FindIndex(l => l.Code == LanguageSetting) + 1);
        set
        {
            if (value < 0 || value > Words.Languages.Count) return;
            LanguageSetting = value == 0 ? Words.Auto : Words.Languages[value - 1].Code;
        }
    }

    partial void OnLanguageSettingChanged(string value)
    {
        OnPropertyChanged(nameof(LanguageIndex));
        Words.Use(value);
        SayAgain();
    }

    /// <summary>
    /// The lists a picker is made of are said again in the new language. Each picker's place is kept:
    /// a list that is swapped under a picker would otherwise tell the model that nothing is chosen.
    /// </summary>
    public void SayAgain()
    {
        var (layout, repeat, size, colour, look, typeface) = (LayoutIndex, RepeatIndex, SubtitleSizeIndex, SubtitleColourIndex, LookIndex, TypefaceIndex);
        var sleep = SleepIndex;
        var themeMode = ThemeModeIndex;

        var wasNothing = Words.Languages.Any(l => Words.In(l.Code, NothingKey) == Title);

        LayoutChoices = Enum.GetNames<PlayerLayout>().Select(Words.T).ToList();
        RepeatChoices = Said("Repeat off", "Repeat all", "Repeat one");
        SubtitleSizes = Said("Small", "Normal", "Large", "Very large");
        SubtitleColours = Said("White", "Yellow", "Cyan", "Green");
        var evenVolume = EvenVolumeIndex;
        EvenVolumeChoices = Said("Leave as recorded", "Each track", "Each album");
        EvenVolumeIndex = evenVolume;
        RenameSound();
        RenameVisuals();
        SleepChoices = Said("No timer", "15 minutes", "30 minutes", "60 minutes", "End of chapter");
        ThemeModes = Said("Auto", "Light", "Dark");
        TypefaceChoices = TypefaceNames();

        // The pickers have just been told that nothing is chosen, and said so to the model: put the places back.
        LayoutIndex = layout;
        RepeatIndex = repeat;
        SubtitleSizeIndex = size;
        SubtitleColourIndex = colour;
        LookIndex = look;
        TypefaceIndex = typeface;
        SleepIndex = sleep;
        ThemeModeIndex = themeMode;
        OnPropertyChanged(nameof(LanguageChoices));
        OnPropertyChanged(nameof(LanguageIndex));
        OnPropertyChanged(nameof(RepeatName));
        OnPropertyChanged(nameof(VersionText));
        OnPropertyChanged(nameof(ReadyText));
        OnPropertyChanged(nameof(RestartText));
        OnPropertyChanged(nameof(UpdateAction));
        OnPropertyChanged(nameof(PlaylistSummary));
        Summarise();
        if (wasNothing) Title = Nothing;
        Message = "";
    }
}
