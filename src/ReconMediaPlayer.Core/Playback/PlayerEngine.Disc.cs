using System.Diagnostics;
using System.Globalization;
using LibVLCSharp.Shared;
using ReconMediaPlayer.Core.Discs;

namespace ReconMediaPlayer.Core.Playback;

/// <summary>A disc's menu as it is to be drawn over the picture.</summary>
/// <param name="Chosen">The button lit, counted from 1.</param>
public sealed record DiscMenuView(DvdPicture? Picture, DvdButtons? Buttons, IReadOnlyList<int> Palette, int Chosen);

public enum MenuArrow { Up, Down, Left, Right }

// A DVD played "from the start": its own opening, menus and buttons. The navigator says what comes
// next; this plays it, one stretch at a time, with the same player as everything else.
public sealed partial class PlayerEngine
{
    // A disc whose menu goes round with nothing to it must not restart the player without pause.
    private static readonly TimeSpan ShortestRound = TimeSpan.FromMilliseconds(500);
    private const int HeldUntilChosen = 255;

    private DvdNavigator? _disc;
    private readonly Stopwatch _sceneClock = new();
    private volatile int _sceneNumber;
    private bool _held;

    /// <summary>Runs what comes next on a disc. The app gives its window's thread; otherwise a worker's.</summary>
    public Action<Action> Post { get; set; } = work => ThreadPool.QueueUserWorkItem(_ => work());

    /// <summary>The menu to draw, or null.</summary>
    public DiscMenuView? Menu { get; private set; }

    public event Action? MenuChanged;

    /// <summary>A disc is being played with its menus.</summary>
    public bool OnDiscWithMenus => _disc is not null;

    /// <summary>The disc is waiting for something to be chosen: arrows and Enter are meant for it.</summary>
    public bool DiscWaits => _disc?.Scene is { } scene &&
        (scene.IsMenu && Menu?.Buttons is not null || _held && scene.Still == HeldUntilChosen);

    private bool InDiscMenu => _disc?.Scene is { IsMenu: true };

    private void StartDisc(string root)
    {
        // Already on it (a setting changed, say): the stretch playing starts again.
        if (_disc is { Scene: not null })
        {
            PlayScene(_disc.Scene is { IsMenu: false } ? Position : null);
            return;
        }
        LeaveDisc();
        var number = _sceneNumber;
        Change(PlayerState.Opening);
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var country = RegionInfo.CurrentRegion.TwoLetterISORegionName;
        // A slow drive mustn't stop the window.
        Task.Run(() => DvdStructure.Read(root)).ContinueWith(read => Post(() =>
        {
            if (_disposed || number != _sceneNumber) return;
            if (read.IsFaulted || read.Result is not { } disc)
            {
                Change(PlayerState.Failed);
                return;
            }
            _disc = new DvdNavigator(disc, new DvdMachine(language, country, DvdMachine.RegionOf(country)));
            _disc.Start();
            PlayScene();
        }), TaskScheduler.Default);
    }

    private void LeaveDisc()
    {
        _sceneNumber++;
        _disc = null;
        _held = false;
        ShowMenu(null);
    }

    private void ShowMenu(DiscMenuView? menu)
    {
        if (menu is null && Menu is null) return;
        Menu = menu;
        MenuChanged?.Invoke();
    }

    // Plays what the navigator has arrived at.
    private void PlayScene(TimeSpan? from = null)
    {
        var number = ++_sceneNumber;
        _held = false;
        ShowMenu(null);
        if (_disc is not { } navigator) return;
        if (navigator.Scene is not { } scene)
        {
            Change(PlayerState.Ended);
            return;
        }
        lock (_shutdown)
        {
            if (_disposed) return;
            _starts++;
            if (NeedsRebuild)
            {
                Release();
                Build();
            }
            else StopPlayer();
        }
        _media?.Dispose();
        DropDvd();
        _onDisc = true;
        var video = DvdDisc.Stretch(navigator.Disc, scene);
        var stream = new DvdTitleStream(navigator.Disc.Folder, video);
        _dvd = (stream, new StreamMediaInput(stream));
        _media = new Media(_vlc, _dvd.Value.Input);
        _media.AddOption(":no-ps-trust-timestamps");
        // The menu's own picture is drawn by us, with the chosen button lit.
        if (scene.IsMenu) _media.AddOption(":no-spu");
        var start = from ?? scene.From;
        _dvdStart = start > TimeSpan.Zero ? start : null;
        _heading = _dvdStart;
        _sceneClock.Restart();
        if (!_player.Play(_media)) Change(PlayerState.Failed);
        else if (scene.IsMenu) LoadMenu(number, scene, video);
    }

    private void LoadMenu(int number, DvdScene scene, DvdTitle video)
    {
        var folder = _disc!.Disc.Folder;
        var wide = scene.Chain.Subtitles.Count > 0 ? Math.Max(0, scene.Chain.Subtitles[0].Wide) : 0;
        Task.Run(() =>
        {
            using var stream = new DvdTitleStream(folder, video);
            return DvdMenuArt.Read(stream, wide);
        }).ContinueWith(read => Post(() =>
        {
            if (_disposed || number != _sceneNumber || _disc is not { } navigator || read.IsFaulted) return;
            var (buttons, picture) = read.Result;
            if (buttons is not null && buttons[buttons.First] is not null) navigator.Machine.HighlightedButton = buttons.First;
            ShowMenu(new DiscMenuView(picture, buttons, scene.Chain.Palette, Chosen(buttons)));
        }), TaskScheduler.Default);
    }

    private int Chosen(DvdButtons? buttons) =>
        buttons is null ? 0 : Math.Clamp(_disc!.Machine.HighlightedButton, 1, buttons.Buttons.Count);

    // A stretch has played to its end.
    private void SceneEnded(int number)
    {
        if (_disposed || number != _sceneNumber || _disc?.Scene is not { } scene) return;
        _held = true;
        if (scene.Still == HeldUntilChosen) return;
        var wait = TimeSpan.FromSeconds(scene.Still);
        if (wait == TimeSpan.Zero && _sceneClock.Elapsed < ShortestRound) wait = ShortestRound;
        if (wait == TimeSpan.Zero) Advance(number);
        else Task.Delay(wait).ContinueWith(_ => Post(() => Advance(number)), TaskScheduler.Default);
    }

    private void Advance(int number)
    {
        if (_disposed || number != _sceneNumber || _disc is null) return;
        _disc.Finished();
        PlayScene();
    }

    /// <summary>An arrow key on a menu.</summary>
    public void MoveInMenu(MenuArrow arrow)
    {
        if (Menu is not { Buttons: { } buttons } menu || buttons[menu.Chosen] is not { } here) return;
        var to = arrow switch
        {
            MenuArrow.Up => here.Up,
            MenuArrow.Down => here.Down,
            MenuArrow.Left => here.ToLeft,
            _ => here.ToRight
        };
        if (buttons[to] is not { } there || to == menu.Chosen) return;
        Choose(to);
        if (there.AtOnce) PressMenu();
    }

    /// <summary>The pointer over a place in the picture, given in its pixels. True on a button.</summary>
    public bool PointAtMenu(int x, int y)
    {
        if (Menu is not { Buttons: { } buttons } menu) return false;
        if (buttons.Buttons.FirstOrDefault(b => b.Holds(x, y)) is not { } button) return false;
        if (button.Number != menu.Chosen) Choose(button.Number);
        return true;
    }

    /// <summary>A click on a place in the picture.</summary>
    public void ClickMenu(int x, int y)
    {
        if (PointAtMenu(x, y) || Menu?.Buttons is null && DiscWaits) PressMenu();
    }

    /// <summary>Enter: presses the lit button, or goes on from a picture that waits.</summary>
    public void PressMenu()
    {
        if (_disposed || _disc is not { } navigator) return;
        if (Menu is { Buttons: { } buttons } menu && buttons[menu.Chosen] is { } button)
        {
            if (navigator.Press(button.Command)) PlayScene();
            // Its command only set something (a sound track, say), and may have moved the light.
            else ShowMenu(menu with { Chosen = Chosen(buttons) });
        }
        else if (DiscWaits) Advance(_sceneNumber);
    }

    /// <summary>To the disc's menu, or from it back to where the video was.</summary>
    public void OpenDiscMenu()
    {
        if (_disposed || _disc is not { } navigator) return;
        if (navigator.DiscMenu(Position)) PlayScene();
    }

    private void Choose(int button)
    {
        if (_disc is null || Menu is not { } menu) return;
        _disc.Machine.HighlightedButton = button;
        ShowMenu(menu with { Chosen = button });
    }

    // The sound and subtitles a disc's menu chose. False while the video hasn't shown them yet.
    private bool ApplyDiscTracks()
    {
        if (_disc?.Scene is not { IsMenu: false } scene || _dvd is not { } dvd) return true;
        var machine = _disc.Machine;
        var done = true;
        if (machine.SoundChosen && _soundChoice is null && machine.System(DvdMachine.SoundTrack) is var sound &&
            sound < scene.Chain.Sound.Count && scene.Chain.Sound[sound] >= 0)
            done &= Pick(Tracks(p => p.AudioTrackDescription), dvd.Stream.SoundStreams, scene.Chain.Sound[sound], _player.SetAudioTrack);
        if (machine.SubtitleChosen && _subtitleChoice is null)
        {
            var chosen = machine.System(DvdMachine.SubtitleTrack);
            var track = chosen & 0x3F;
            if ((chosen & 0x40) == 0) done &= _player.Spu == -1 || _player.SetSpu(-1);
            else if (track < scene.Chain.Subtitles.Count && scene.Chain.Subtitles[track].Wide >= 0)
                done &= Pick(Tracks(p => p.SpuDescription), dvd.Stream.SubtitleStreams, scene.Chain.Subtitles[track].Wide, _player.SetSpu);
        }
        return done;

        // The engine lists tracks in the order the video brought them.
        static bool Pick(IReadOnlyList<TrackInfo> tracks, IReadOnlyList<int> streams, int stream, Func<int, bool> set)
        {
            var at = streams.ToList().IndexOf(stream);
            var order = tracks.Select(t => t.Id).Order().ToList();
            return at >= 0 && at < order.Count && set(order[at]);
        }
    }
}
