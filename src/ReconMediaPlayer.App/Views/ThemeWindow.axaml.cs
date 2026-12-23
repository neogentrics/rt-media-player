using Avalonia.Controls;
using ReconMediaPlayer.App.ViewModels;

namespace ReconMediaPlayer.App.Views;

/// <summary>Colours, look and typeface, each chosen on its own and in force at once.</summary>
public partial class ThemeWindow : Window
{
    public ThemeWindow() => InitializeComponent();

    public ThemeWindow(MainViewModel model) : this()
    {
        Localizer.Follow(this);
        DataContext = model;
        CloseButton.Click += (_, _) => Close();
    }
}
