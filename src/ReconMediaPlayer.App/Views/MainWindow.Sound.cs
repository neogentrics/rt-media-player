using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ReconMediaPlayer.Core.Language;

namespace ReconMediaPlayer.App.Views;

public partial class MainWindow
{
    private EqualiserWindow? _equaliserWindow;

    public void ShowEqualiser()
    {
        if (_equaliserWindow is not null)
        {
            _equaliserWindow.Activate();
            return;
        }
        var window = _equaliserWindow = new EqualiserWindow(Model);
        window.Closed += (_, _) => _equaliserWindow = null;
        DressWindow(window, Skin);
        TakeKeys(window);
        window.Show((Window?)_skinWindow ?? this);
    }

    private async Task PickFolderToMeasure(Window owner)
    {
        var picked = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = Words.T("Measure the loudness of a folder")
        });
        if (LocalPaths(picked).FirstOrDefault() is { } folder) await Model.MeasureFolder(folder);
    }
}
