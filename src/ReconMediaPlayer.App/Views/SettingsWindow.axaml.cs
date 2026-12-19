using Avalonia.Controls;
using ReconMediaPlayer.App.ViewModels;

namespace ReconMediaPlayer.App.Views;

/// <summary>The choices that are made now and then. Each takes effect at once.</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow() => InitializeComponent();

    public SettingsWindow(MainViewModel model, Action restartToUpdate) : this()
    {
        Localizer.Follow(this);
        DataContext = model;
        CheckNowButton.Click += async (_, _) => await model.LookForUpdate(asked: true);
        RestartNowButton.Click += (_, _) => restartToUpdate();
        CloseButton.Click += (_, _) => Close();
    }
}
