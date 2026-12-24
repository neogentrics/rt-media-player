using Avalonia.Controls;
using ReconMediaPlayer.App.ViewModels;

namespace ReconMediaPlayer.App.Views;

/// <summary>Ten bands and a preamp. Each change is heard at once.</summary>
public partial class EqualiserWindow : Window
{
    public EqualiserWindow() => InitializeComponent();

    public EqualiserWindow(MainViewModel model) : this()
    {
        Localizer.Follow(this);
        DataContext = model;
        FlatButton.Click += (_, _) => model.FlattenEqualiser();
        CloseButton.Click += (_, _) => Close();
    }
}
