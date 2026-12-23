using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.App.Views;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Session;
using ReconMediaPlayer.TestMedia;

namespace ReconMediaPlayer.App.Tests;

public sealed class AudiobookWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-listen-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string In(string name) => Path.Combine(_folder, name);

    private MainWindow Open()
    {
        var window = new MainWindow(new PlayerEngine("--aout=dummy"), new SessionStore(In("data")));
        window.PickPlaylistPath = () => Task.FromResult<string?>(null);
        window.OfferSaveAs = _ => Task.FromResult(false);
        window.Show();
        return window;
    }

    private static void Close(MainWindow window)
    {
        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task Until(Func<bool> condition)
    {
        var end = DateTime.UtcNow.AddSeconds(20);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            await Task.Delay(20);
        }
    }

    // Three made-up chapters in one file. Null where ffmpeg isn't installed.
    private string? MakeM4b()
    {
        var wav = In("tone.wav");
        MediaFactory.WriteWav(wav, seconds: 30);
        var marks = In("chapters.txt");
        File.WriteAllText(marks, ";FFMETADATA1\ntitle=A Made-up Book\n"
            + string.Concat(Enumerable.Range(0, 3).Select(i =>
                $"[CHAPTER]\nTIMEBASE=1/1000\nSTART={i * 10000}\nEND={(i + 1) * 10000}\ntitle={new[] { "The Door", "The Stair", "The Roof" }[i]}\n")));
        var book = In("book.m4b");
        var start = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true };
        foreach (var arg in new[] { "-hide_banner", "-loglevel", "error", "-y", "-i", wav, "-i", marks,
                     "-map_metadata", "1", "-map_chapters", "1", "-c:a", "aac", "-f", "ipod", book })
            start.ArgumentList.Add(arg);
        try
        {
            using var ffmpeg = Process.Start(start)!;
            var errors = ffmpeg.StandardError.ReadToEnd();
            ffmpeg.WaitForExit();
            Assert.True(ffmpeg.ExitCode == 0, errors);
            return book;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Assert.True(Environment.GetEnvironmentVariable("RMP_REQUIRE_FFMPEG") is null, "ffmpeg is needed");
            return null;
        }
    }

    private string MakeFolderBook()
    {
        var folder = In("A Made-up Audiobook");
        Directory.CreateDirectory(folder);
        foreach (var part in new[] { "1 The Door", "2 The Stair", "10 The Roof" })
            MediaFactory.WriteWav(Path.Combine(folder, part + ".wav"), seconds: 30);
        return folder;
    }

    [AvaloniaFact]
    public async Task AnM4bShowsItsChaptersAndCarriesOnAfterClosing()
    {
        if (MakeM4b() is not { } book) return;
        var window = Open();
        var model = window.Model;
        model.Open([book]);
        await Until(() => model.ChapterRows.Count == 3);
        Assert.Equal(["The Door", "The Stair", "The Roof"], model.ChapterRows.Select(r => r.Title));
        Assert.True(model.HasBook);
        Assert.True(model.ShowChapters);

        model.GoToChapterCommand.Execute(model.ChapterRows[1]);
        await Until(() => model.ChapterRows[1].IsCurrent && model.Engine.Position > TimeSpan.FromSeconds(10.5));
        model.NextCommand.Execute(null); // to the next chapter, in the same file
        await Until(() => model.ChapterRows[2].IsCurrent && model.Engine.Position > TimeSpan.FromSeconds(20));
        model.PreviousCommand.Execute(null);
        await Until(() => model.ChapterRows[1].IsCurrent);

        await Until(() => model.Engine.Position > TimeSpan.FromSeconds(11));
        model.PlayPauseCommand.Execute(null);
        await Until(() => model.Engine.State == PlayerState.Paused);
        var left = model.Engine.Position;
        Close(window);

        // Opened again, as a person would the next day.
        var again = Open();
        again.Model.Open([book]);
        await Until(() => again.Model.Engine.State == PlayerState.Playing);
        again.Model.PlayPauseCommand.Execute(null);
        await Until(() => again.Model.Engine.State == PlayerState.Paused);
        Assert.InRange((again.Model.Engine.Position - left).TotalSeconds, -1, 1);
        Assert.StartsWith("Carrying on from", again.Model.BookNote);
        Close(again);
    }

    [AvaloniaFact]
    public async Task AFolderOfNumberedFilesIsOneBook()
    {
        var folder = MakeFolderBook();
        var window = Open();
        var model = window.Model;
        model.Open([folder]);
        await Until(() => model.ChapterRows.Count == 3 && model.Engine.State == PlayerState.Playing);
        Assert.Equal(["1 The Door", "2 The Stair", "10 The Roof"], model.ChapterRows.Select(r => r.Title));
        Assert.True(model.IsFolderBook); // its folder says so

        model.GoToChapterCommand.Execute(model.ChapterRows[1]);
        await Until(() => model.ChapterRows[1].IsCurrent && model.Engine.State == PlayerState.Playing
            && model.Engine.Path!.EndsWith("2 The Stair.wav", StringComparison.Ordinal));
        model.PositionSeconds = 12;
        await Until(() => model.Engine.Position > TimeSpan.FromSeconds(12.2));
        model.PlayPauseCommand.Execute(null);
        await Until(() => model.Engine.State == PlayerState.Paused);
        var left = model.Engine.Position;
        Close(window);

        var again = Open();
        again.Model.Open([folder]);
        await Until(() => again.Model.Engine.State == PlayerState.Playing);
        again.Model.PlayPauseCommand.Execute(null);
        await Until(() => again.Model.Engine.State == PlayerState.Paused);
        Assert.EndsWith("2 The Stair.wav", again.Model.Engine.Path);
        Assert.InRange((again.Model.Engine.Position - left).TotalSeconds, -1, 1);

        // The person's say outlasts the guess.
        again.Model.IsFolderBook = false;
        Assert.False(again.Model.HasChapterRows);
        Close(again);
    }

    [AvaloniaFact]
    public async Task ACueSheetOpensAsOneAlbumWithItsTracks()
    {
        MediaFactory.WriteWav(In("album.wav"), seconds: 30);
        File.WriteAllText(In("album.cue"), "TITLE \"Three Parts\"\nFILE \"album.wav\" WAVE\n"
            + " TRACK 01 AUDIO\n  TITLE \"One\"\n  INDEX 01 00:00:00\n"
            + " TRACK 02 AUDIO\n  TITLE \"Two\"\n  INDEX 01 00:10:00\n"
            + " TRACK 03 AUDIO\n  TITLE \"Three\"\n  INDEX 01 00:20:00\n");
        var window = Open();
        var model = window.Model;
        model.Open([In("album.cue")]);
        await Until(() => model.ChapterRows.Count == 3 && model.Engine.State == PlayerState.Playing);
        Assert.Equal(["One", "Two", "Three"], model.ChapterRows.Select(r => r.Title));
        model.NextCommand.Execute(null);
        await Until(() => model.ChapterRows[1].IsCurrent && model.Engine.Position > TimeSpan.FromSeconds(10));
        Close(window);
    }

    [AvaloniaFact]
    public async Task TheSleepTimerFadesAndPauses()
    {
        var folder = MakeFolderBook();
        var window = Open();
        var model = window.Model;
        model.Volume = 80;
        model.Open([folder]);
        await Until(() => model.Engine.State == PlayerState.Playing);

        model.SleepIndex = (int)SleepChoice.Minutes15;
        Assert.StartsWith("Stops in", model.SleepText);
        model.SleepStep(DateTime.UtcNow.AddMinutes(15).AddSeconds(-5));
        Assert.InRange(model.Engine.Fade, 0.3, 0.6);
        Assert.Equal(80, model.Volume); // the person's volume isn't moved
        model.SleepStep(DateTime.UtcNow.AddMinutes(15));
        Assert.Equal(0, model.SleepIndex);
        Assert.Equal("", model.SleepText);
        await Until(() => model.Engine.State == PlayerState.Paused && model.Engine.Fade == 1);
        Close(window);
    }

    [AvaloniaFact]
    public async Task ABookmarkIsKeptWithItsNote()
    {
        var folder = MakeFolderBook();
        var window = Open();
        var model = window.Model;
        model.Open([folder]);
        await Until(() => model.Engine.State == PlayerState.Playing);
        model.PositionSeconds = 8;
        await Until(() => model.Engine.Position > TimeSpan.FromSeconds(8.2));
        model.MarkCommand.Execute(null);
        model.BookmarkRows.Single().Name = "where the map is";
        Close(window);

        var again = Open();
        again.Model.Open([folder]);
        await Until(() => again.Model.BookmarkRows.Count == 1 && again.Model.Engine.State == PlayerState.Playing);
        var mark = again.Model.BookmarkRows[0];
        Assert.Equal("where the map is", mark.Name);
        again.Model.GoToBookmarkCommand.Execute(mark);
        await Until(() => again.Model.Engine.Position > TimeSpan.FromSeconds(8));
        again.Model.DeleteBookmarkCommand.Execute(mark);
        Assert.Empty(again.Model.BookmarkRows);
        Close(again);
    }
}
