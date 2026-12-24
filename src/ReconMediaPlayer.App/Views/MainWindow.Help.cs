using Avalonia.Controls;
using ReconMediaPlayer.Core.Help;

namespace ReconMediaPlayer.App.Views;

// Help Center, About and the tutorial.
public partial class MainWindow
{
    private HelpWindow? _helpWindow;
    private AboutWindow? _aboutWindow;
    private int _tourStep = -1;     // -1: not showing a step
    private bool _offering;
    private string? _practice;

    public HelpWindow? OpenHelp => _helpWindow;
    public AboutWindow? OpenAbout => _aboutWindow;
    public bool IsTutorialShowing => TutorialCard.IsVisible;

    private void SetUpHelp()
    {
        TutorialBack.Click += (_, _) => GoToStep(_tourStep - 1);
        TutorialNext.Click += (_, _) => Advance();
        TutorialSkip.Click += (_, _) => EndTour(finished: false);
        TutorialPractice.Click += (_, _) => PlayPractice();
        // Before the playlist is kept, so the practice sound is never remembered.
        Closing += (_, _) => RemovePractice();
        Closed += (_, _) =>
        {
            if (_practice is not null) try { File.Delete(_practice); } catch (IOException) { }
        };
        Opened += (_, _) =>
        {
            if (_store is not null && Tutorial.ShouldOffer(_settings)) Offer();
        };
    }

    private void ShowHelp()
    {
        if (_helpWindow is not null)
        {
            _helpWindow.Activate();
            return;
        }
        var window = _helpWindow = new HelpWindow(HelpGuides.Load(Path.Combine(AppContext.BaseDirectory, "help")), DoFromHelp);
        window.Closed += (_, _) => _helpWindow = null;
        DressWindow(window, Skin);
        TakeKeys(window);
        PopupFit.Follow(window, this);
        window.Show(this);
    }

    // What a button in a guide may do (see HelpMarkdown.Actions).
    private void DoFromHelp(string action)
    {
        Activate();
        switch (action)
        {
            case "settings": ShowSettings(); break;
            case "web-address": Model.ShowAddressBoxCommand.Execute(null); break;
            case "commands": ShowPalette(); break;
            case "tutorial": StartTutorial(); break;
            case "open-file": OpenFiles(this, new Avalonia.Interactivity.RoutedEventArgs()); break;
        }
    }

    private void ShowAbout()
    {
        if (_aboutWindow is not null)
        {
            _aboutWindow.Activate();
            return;
        }
        var version = AppInfo.Version;
        var window = _aboutWindow = new AboutWindow(Model.Updater?.Version ?? version, Model.Updater?.Portable == true, _engine.EngineVersion, ShowWhatsNew);
        window.Closed += (_, _) => _aboutWindow = null;
        DressWindow(window, Skin);
        TakeKeys(window);
        PopupFit.Follow(window, this);
        window.Show(this);
    }

    // ---- The tutorial

    private void Offer()
    {
        _offering = true;
        _tourStep = -1;
        TutorialCount.Text = "";
        TutorialTitle.Text = Words.T("Take a one-minute tour?");
        TutorialText.Text = Words.T("It plays a practice sound and shows the main things. You can skip it, and play it again from Help, Tutorial.");
        TutorialPractice.IsVisible = TutorialBack.IsVisible = false;
        TutorialNext.Content = Words.T("Start the tour");
        TutorialSkip.Content = Words.T("Not now");
        TutorialCard.IsVisible = true;
    }

    /// <summary>From Help, Tutorial: where it stopped, or the beginning.</summary>
    public void StartTutorial()
    {
        _offering = false;
        GoToStep(Tutorial.Resume(_settings));
    }

    private void Advance()
    {
        if (_offering) StartTutorial();
        else if (_tourStep >= Tutorial.Steps.Count - 1) EndTour(finished: true);
        else GoToStep(_tourStep + 1);
    }

    private void GoToStep(int step)
    {
        _offering = false;
        _tourStep = Math.Clamp(step, 0, Tutorial.Steps.Count - 1);
        Tutorial.Go(_settings, _tourStep);
        var current = Tutorial.Steps[_tourStep];
        TutorialCount.Text = Words.F("Step {0} of {1}", _tourStep + 1, Tutorial.Steps.Count);
        TutorialTitle.Text = Words.T(current.Title);
        TutorialText.Text = Words.T(current.Text);
        TutorialPractice.IsVisible = current.Practice;
        TutorialBack.IsVisible = _tourStep > 0;
        TutorialNext.Content = Words.T(_tourStep == Tutorial.Steps.Count - 1 ? "Done" : "Next");
        TutorialSkip.Content = Words.T("Skip the tour");
        TutorialCard.IsVisible = true;
    }

    private void EndTour(bool finished)
    {
        // Skipping part way keeps the place, so Help, Tutorial carries on from there.
        if (finished) Tutorial.Finish(_settings);
        else Tutorial.Skip(_settings);
        _offering = false;
        _tourStep = -1;
        TutorialCard.IsVisible = false;
        RemovePractice();
    }

    // A short sound made on the spot. It is added to the playlist beside what is there and
    // played, then taken out again when the tour ends.
    private void PlayPractice()
    {
        _practice = PracticeSound.Write(Path.GetTempPath());
        var path = _practice;
        Model.PracticePath = path;
        Model.Add([path]);
        if (Model.Queue.Items.FirstOrDefault(i => i.Path == path) is { } item) Model.PlayChosen(item);
    }

    private void RemovePractice()
    {
        if (_practice is null) return;
        var path = _practice;
        var items = Model.Queue.Items.Where(i => i.Path == path).ToList();
        if (items.Count == 0) return;
        if (Model.Queue.Current is { } current && items.Contains(current)) Model.StopCommand.Execute(null);
        Model.Queue.Remove(items);
    }
}
