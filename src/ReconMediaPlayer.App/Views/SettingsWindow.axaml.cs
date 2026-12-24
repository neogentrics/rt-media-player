using System.Diagnostics;
using Avalonia.Controls;
using ReconMediaPlayer.App.ViewModels;

namespace ReconMediaPlayer.App.Views;

/// <summary>Preferences: the choices that are made now and then. Each takes effect at once.</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow() => InitializeComponent();

    public SettingsWindow(MainViewModel model, Action restartToUpdate, Action showTheme, Func<Task> addFolder,
        Action showEqualiser, Func<Task> measureFolder, Action showVisualiser,
        Func<Task> addSkin, Action removeSkin, Action showApps) : this()
    {
        Localizer.Follow(this);
        DataContext = model;
        ThemeButton.Click += (_, _) => showTheme();
        AccessThemeButton.Click += (_, _) => showTheme();
        AppsWindowButton.Click += (_, _) => showApps();
        AddFolderButton.Click += async (_, _) => await addFolder();
        RemoveFolderButton.Click += (_, _) =>
        {
            if (FolderList.SelectedItem is string folder) model.Library.RemoveFolder(folder);
        };
        RefreshButton.Click += async (_, _) => await model.Library.Scan();
        FileTypes.IsVisible = OperatingSystem.IsWindows();
        FileTypesButton.Click += (_, _) => OpenDefaultApps();
        ShowOutputs(model);
        VisualiserButton.Click += (_, _) => showVisualiser();
        AddSkinButton.Click += async (_, _) => await addSkin();
        RemoveSkinButton.Click += (_, _) => removeSkin();
        EqualiserButton.Click += (_, _) => showEqualiser();
        MeasureButton.Click += async (_, _) => await measureFolder();
        StopMeasureButton.Click += (_, _) => model.StopMeasuring();
        // The answer is said here, where the person asked, not on the player behind this window.
        CheckNowButton.Click += async (_, _) =>
        {
            UpdateAnswer.Text = await model.LookForUpdate(asked: true, here: true);
            // Not said twice where the line above already says it.
            UpdateAnswer.IsVisible = !string.IsNullOrEmpty(UpdateAnswer.Text) && UpdateAnswer.Text != model.VersionText;
        };
        RestartNowButton.Click += (_, _) => restartToUpdate();
        CloseButton.Click += (_, _) => Close();
    }

    private void ShowOutputs(MainViewModel model)
    {
        var devices = model.OutputChoices();
        OutputBox.ItemsSource = devices.Select(d => d.Name).ToList();
        OutputBox.SelectedIndex = Math.Max(0, devices.ToList().FindIndex(d => d.Id == model.OutputDevice));
        OutputBox.SelectionChanged += (_, _) =>
        {
            if (OutputBox.SelectedIndex >= 0) model.OutputDevice = devices[OutputBox.SelectedIndex].Id;
        };
    }

    // Windows' own page: the app never makes itself the default for anything.
    private static void OpenDefaultApps()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:defaultapps?registeredAppUser=RT%20Media%20Player") { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // No settings page to open: nothing changes.
        }
    }
}
