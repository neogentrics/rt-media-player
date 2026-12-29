using Avalonia.Controls;
using Avalonia.Media;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.Views;

/// <summary>The sound, drawn.</summary>
public partial class VisualiserWindow : Window
{
    public VisualiserWindow() => InitializeComponent();

    public VisualiserWindow(MainViewModel model, VisualFeed feed, Func<IBrush> colour) : this()
    {
        Localizer.Follow(this);
        DataContext = model;
        View = new VisualiserView(feed, () => (VisualStyle)model.VisualStyleIndex, () => model.CalmVisuals, colour)
        {
            Preview = () => !model.IsPlaying,
            Several = () => model.VisualColourIndex != 1
        };
        Stage.Child = View;
        void Tell()
        {
            Note.Text = model.CalmVisuals ? Words.T("Calm mode is on: nothing moves.")
                : !feed.Available ? Words.T("The visualiser works with files, not with discs or web addresses.")
                : !model.IsPlaying ? Words.T("A preview. Play a sound file to see it move with the music.")
                : "";
            Note.IsVisible = Note.Text.Length > 0;
        }
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(MainViewModel.CalmVisuals) or nameof(MainViewModel.Title) or nameof(MainViewModel.LanguageSetting)
                or nameof(MainViewModel.IsPlaying)) Tell();
            // Calm mode draws nothing new by itself, so a new choice is drawn here.
            if (e.PropertyName is nameof(MainViewModel.VisualStyleIndex) or nameof(MainViewModel.VisualColourIndex))
                View.InvalidateVisual();
        }
        model.PropertyChanged += Changed;
        Closed += (_, _) => model.PropertyChanged -= Changed;
        Tell();
    }

    public VisualiserView View { get; private set; } = null!;
}
