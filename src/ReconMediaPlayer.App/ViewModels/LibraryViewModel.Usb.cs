using CommunityToolkit.Mvvm.ComponentModel;
using ReconMediaPlayer.Core.Library;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.App.ViewModels;

// USB drives: what is plugged in, and the music and videos on the one being looked at.
public sealed partial class LibraryViewModel
{
    private Task _checkingDrives = Task.CompletedTask;
    private IReadOnlyList<LibraryItem> _driveFiles = [];
    private bool _readingDrive;

    public Func<IReadOnlyList<UsbDrive>> FindDrives { get; set; } = UsbDrives.Find;

    [ObservableProperty] private IReadOnlyList<UsbDrive> _plugged = [];

    /// <summary>The drive whose page it is.</summary>
    public UsbDrive? Drive { get; private set; }

    public Task CheckDrives() => _checkingDrives.IsCompleted ? _checkingDrives = LookForDrives() : _checkingDrives;

    private async Task LookForDrives()
    {
        var find = FindDrives;
        var found = await Task.Run(find);
        if (found.SequenceEqual(Plugged)) return;
        Plugged = found;
        if (Drive is null || found.Contains(Drive)) return;
        // The drive whose page was up has gone.
        Drive = null;
        _driveFiles = [];
        if (Page == LibraryPageKind.Drive) Page = LibraryPageKind.Home;
    }

    public async Task OpenDrive(UsbDrive drive)
    {
        Drive = drive;
        _driveFiles = [];
        _readingDrive = true;
        if (Page == LibraryPageKind.Drive) Refresh();
        else Page = LibraryPageKind.Drive;
        var files = await Task.Run(() => FilesOn(drive));
        if (Drive != drive) return;
        _driveFiles = files;
        _readingDrive = false;
        if (Page == LibraryPageKind.Drive) Refresh();
    }

    // Listed by name: reading every file's tags from a stick would take minutes.
    private static List<LibraryItem> FilesOn(UsbDrive drive)
    {
        try
        {
            return MediaFiles.Expand([drive.Root]).Select(path => new LibraryItem
            {
                Path = path, Folder = drive.Root, Title = System.IO.Path.GetFileNameWithoutExtension(path)
            }).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
