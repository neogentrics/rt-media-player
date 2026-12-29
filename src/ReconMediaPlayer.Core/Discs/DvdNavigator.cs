namespace ReconMediaPlayer.Core.Discs;

public enum DvdPlace { FirstPlay, TitleMenu, SetMenu, Video }

/// <summary>A stretch of a disc to play without stopping: parts of one program chain.</summary>
public sealed record DvdScene
{
    public required DvdPlace Place { get; init; }

    /// <summary>The title set; 0 for the disc's own menus and its first play.</summary>
    public required int TitleSet { get; init; }

    public required int ChainNumber { get; init; }
    public required DvdChain Chain { get; init; }

    /// <summary>The first and last part of the chain to play, counted from 1.</summary>
    public required int FirstPart { get; init; }
    public required int LastPart { get; init; }

    /// <summary>How far into the stretch to begin.</summary>
    public TimeSpan From { get; init; }

    /// <summary>The disc's number for the video, where this is one.</summary>
    public int Title { get; init; }

    /// <summary>Seconds the last picture is held when it has played; 255 until something is chosen.</summary>
    public int Still { get; init; }

    public bool IsMenu => Place != DvdPlace.Video;

    public IEnumerable<DvdPart> Parts =>
        Chain.Parts.Skip(FirstPart - 1).Take(LastPart - FirstPart + 1).Where(part => !part.OtherAngle);
}

/// <summary>
/// Moves around a DVD the way the disc says to: what plays first, what follows each thing, and where
/// each button leads. It only decides; playing is the player's work.
/// </summary>
public sealed class DvdNavigator(DvdStructure disc, DvdMachine machine)
{
    // Chains with nothing to play can send the player round for ever.
    private const int MostMoves = 100;

    private Place? _resume;
    private int _moves;

    private sealed record Place(DvdPlace Where, int TitleSet, int Chain, int Part, TimeSpan At, int[] Registers);

    public DvdStructure Disc => disc;
    public DvdMachine Machine => machine;

    /// <summary>What is to be played now; null when the disc has stopped.</summary>
    public DvdScene? Scene { get; private set; }

    public bool CanResume => _resume is not null;

    /// <summary>Begins as a player does when the disc is put in.</summary>
    public void Start()
    {
        _resume = null;
        _moves = 0;
        if (disc.FirstPlay is { } first) Enter(DvdPlace.FirstPlay, 0, 0, first);
        if (Scene is not null) return;
        // A disc whose own start leads nowhere still has a menu or a video to show.
        _moves = 0;
        Follow(new DvdGo(DvdGoKind.TitleMenu) { Menu = 2 });
        if (Scene is null && disc.Titles.Count > 0)
        {
            _moves = 0;
            Follow(new DvdGo(DvdGoKind.Title) { Number = 1 });
        }
    }

    /// <summary>The scene has played, and been held as long as it asks.</summary>
    public void Finished()
    {
        if (Scene is not { } scene) return;
        _moves = 0;
        var last = scene.LastPart >= 1 && scene.LastPart <= scene.Chain.Parts.Count ? scene.Chain.Parts[scene.LastPart - 1] : null;
        var command = last?.Command ?? 0;
        if (command > 0 && command <= scene.Chain.PartCommands.Count && machine.Run(scene.Chain.PartCommands[command - 1]) is { } go)
        {
            Follow(go, scene.LastPart);
            return;
        }
        Play(scene.LastPart + 1);
    }

    /// <summary>A button was chosen. False when its command only changed a setting.</summary>
    public bool Press(ulong command, TimeSpan at = default)
    {
        if (Scene is not { } scene) return false;
        _moves = 0;
        if (machine.Run(command) is not { } go) return false;
        Follow(go, scene.FirstPart, at);
        return true;
    }

    /// <summary>The remote control's "menu" button: to the menu, or from it back to the video.</summary>
    /// <param name="at">How far into the scene the video had got.</param>
    public bool DiscMenu(TimeSpan at = default)
    {
        if (Scene is not { } scene) return false;
        _moves = 0;
        if (scene.IsMenu)
        {
            if (_resume is null) return false;
            Resume();
            return true;
        }
        var language = Language;
        var entry = disc.MenuEntry(scene.TitleSet, language, 3);
        var (place, set, number) = entry > 0
            ? (DvdPlace.SetMenu, scene.TitleSet, entry)
            : (DvdPlace.TitleMenu, 0, disc.MenuEntry(0, language, 2));
        if (number == 0 || disc.Menu(set, language, number) is not { } chain) return false;
        Remember(scene.FirstPart, at);
        Enter(place, set, number, chain);
        return true;
    }

    private string Language
    {
        get
        {
            var letters = machine.System(DvdMachine.MenuLanguage);
            return new string([(char)(letters >> 8), (char)(letters & 0xFF)]);
        }
    }

    private void Enter(DvdPlace place, int titleSet, int number, DvdChain chain, int program = 1, bool before = true)
    {
        if (++_moves > MostMoves)
        {
            Scene = null;
            return;
        }
        // The chain is the one "current" from here, so that its own commands can move within it.
        Scene = new DvdScene { Place = place, TitleSet = titleSet, ChainNumber = number, Chain = chain, FirstPart = 1, LastPart = 0 };
        if (place == DvdPlace.Video) machine.SetSystem(DvdMachine.Chain, number);
        if (before && machine.Run(chain.Before) is { } go)
        {
            Follow(go);
            return;
        }
        Play(program >= 1 && program <= chain.Programs.Count ? chain.Programs[program - 1] : 1);
    }

    // Plays the current chain from a part; past its end come the commands after it.
    private void Play(int part, TimeSpan extra = default)
    {
        if (Scene is not { } scene) return;
        var parts = scene.Chain.Parts;
        while (part <= parts.Count && parts[part - 1].OtherAngle) part++;
        if (part > parts.Count || part < 1)
        {
            End();
            return;
        }
        int first = part, last = part;
        // A video's parts run on into each other; only one that stops or has a command breaks it. A
        // menu goes part by part.
        if (scene.Place == DvdPlace.Video)
        {
            bool Stops(int number) => parts[number - 1].Still > 0 || parts[number - 1].Command > 0;
            while (first > 1 && !Stops(first - 1)) first--;
            while (last < parts.Count && !Stops(last)) last++;
        }
        var from = extra;
        for (var i = first; i < part; i++)
            if (!parts[i - 1].OtherAngle) from += parts[i - 1].Length;
        var still = parts[last - 1].Still;
        if (still == 0 && last == parts.Count) still = scene.Chain.Still;

        var title = 0;
        if (scene.Place == DvdPlace.Video)
        {
            var inSet = machine.System(DvdMachine.SetTitle);
            title = disc.Titles.FirstOrDefault(t => t.TitleSet == scene.TitleSet && t.InSet == inSet)?.Number
                ?? disc.Titles.FirstOrDefault(t => t.TitleSet == scene.TitleSet)?.Number ?? 0;
            var program = scene.Chain.Programs.Count(start => start <= part);
            machine.SetSystem(DvdMachine.Chapter, Math.Max(1, program));
        }
        Scene = scene with { FirstPart = first, LastPart = last, From = from, Still = still, Title = title };
    }

    // The chain has played out: its commands, then whatever chain it names as next.
    private void End()
    {
        if (Scene is not { } scene) return;
        if (++_moves > MostMoves)
        {
            Scene = null;
            return;
        }
        if (machine.Run(scene.Chain.After) is { } go) Follow(go, scene.Chain.Parts.Count);
        else if (scene.Chain.Next != 0) Go(scene.Chain.Next);
        else Scene = null;
    }

    // To another chain of the same place.
    private void Go(int number)
    {
        if (Scene is not { } scene) return;
        var chain = scene.Place switch
        {
            DvdPlace.Video => disc.Video(scene.TitleSet, number),
            DvdPlace.FirstPlay => null,
            _ => disc.Menu(scene.TitleSet, Language, number)
        };
        if (chain is null) Scene = null;
        else Enter(scene.Place, scene.TitleSet, number, chain);
    }

    private int ProgramOf(int part) => Math.Max(1, Scene?.Chain.Programs.Count(start => start <= part) ?? 1);

    private void Follow(DvdGo go, int part = 1, TimeSpan at = default)
    {
        if (++_moves > MostMoves)
        {
            Scene = null;
            return;
        }
        if (go.Button != 0) machine.HighlightedButton = go.Button;
        if (go.Call && Scene is { Place: DvdPlace.Video }) Remember(go.ResumePart > 0 ? go.ResumePart : part, go.ResumePart > 0 ? default : at);
        var chain = Scene?.Chain;
        switch (go.Kind)
        {
            case DvdGoKind.TopPart: Play(part); break;
            case DvdGoKind.NextPart: Play(part + 1); break;
            case DvdGoKind.PreviousPart: Play(Math.Max(1, part - 1)); break;
            case DvdGoKind.TopProgram: Program(ProgramOf(part)); break;
            case DvdGoKind.NextProgram: Program(ProgramOf(part) + 1); break;
            case DvdGoKind.PreviousProgram: Program(Math.Max(1, ProgramOf(part) - 1)); break;
            case DvdGoKind.TopChain when Scene is { } now: Enter(now.Place, now.TitleSet, now.ChainNumber, now.Chain); break;
            case DvdGoKind.NextChain when chain is { Next: not 0 }: Go(chain.Next); break;
            case DvdGoKind.PreviousChain when chain is { Previous: not 0 }: Go(chain.Previous); break;
            case DvdGoKind.UpChain when chain is { Up: not 0 }: Go(chain.Up); break;
            case DvdGoKind.TailChain: End(); break;
            case DvdGoKind.Resume: Resume(); break;
            case DvdGoKind.Chain: Go(go.Number); break;
            case DvdGoKind.Chapter when Scene is { Place: DvdPlace.Video } now:
                Chapter(now.TitleSet, machine.System(DvdMachine.SetTitle), go.Number, before: false);
                break;
            case DvdGoKind.Program: Program(go.Number); break;
            case DvdGoKind.Part: Play(go.Number); break;
            case DvdGoKind.Title:
                if (disc.Titles.FirstOrDefault(t => t.Number == go.Number) is { } entry) Chapter(entry.TitleSet, entry.InSet, 1);
                else Scene = null;
                break;
            case DvdGoKind.SetTitle when Scene is { } now: Chapter(now.TitleSet, go.InSet, 1); break;
            case DvdGoKind.SetChapter when Scene is { } now: Chapter(now.TitleSet, go.InSet, go.Number); break;
            case DvdGoKind.FirstPlay when disc.FirstPlay is { } first: Enter(DvdPlace.FirstPlay, 0, 0, first); break;
            case DvdGoKind.TitleMenu: Menu(DvdPlace.TitleMenu, 0, go.Menu == 0 ? 2 : go.Menu); break;
            case DvdGoKind.SetMenu:
            {
                var set = go.TitleSet != 0 ? go.TitleSet : Scene?.TitleSet is > 0 and var current ? current : 1;
                if (go.InSet != 0)
                {
                    machine.SetSystem(DvdMachine.SetTitle, go.InSet);
                    if (disc.Titles.FirstOrDefault(t => t.TitleSet == set && t.InSet == go.InSet) is { } named)
                        machine.SetSystem(DvdMachine.Title, named.Number);
                }
                Menu(DvdPlace.SetMenu, set, go.Menu == 0 ? 3 : go.Menu);
                break;
            }
            case DvdGoKind.ManagerChain:
                if (disc.Menu(0, Language, go.Number) is { } menu) Enter(DvdPlace.TitleMenu, 0, go.Number, menu);
                else Scene = null;
                break;
            default: Scene = null; break;
        }
    }

    private void Program(int number)
    {
        if (Scene is not { } scene) return;
        if (number <= scene.Chain.Programs.Count && number >= 1) Play(scene.Chain.Programs[number - 1]);
        else End();
    }

    private void Menu(DvdPlace place, int titleSet, int kind)
    {
        var number = disc.MenuEntry(titleSet, Language, kind);
        if (number > 0 && disc.Menu(titleSet, Language, number) is { } chain) Enter(place, titleSet, number, chain);
        else Scene = null;
    }

    private void Chapter(int titleSet, int inSet, int chapter, bool before = true)
    {
        var chapters = disc.Chapters(titleSet, inSet);
        if (chapter < 1 || chapter > chapters.Count || disc.Video(titleSet, chapters[chapter - 1].Chain) is not { } chain)
        {
            Scene = null;
            return;
        }
        machine.SetSystem(DvdMachine.SetTitle, inSet);
        if (disc.Titles.FirstOrDefault(t => t.TitleSet == titleSet && t.InSet == inSet) is { } entry)
            machine.SetSystem(DvdMachine.Title, entry.Number);
        Enter(DvdPlace.Video, titleSet, chapters[chapter - 1].Chain, chain, chapters[chapter - 1].Program, before);
    }

    private void Remember(int part, TimeSpan at)
    {
        if (Scene is not { } scene) return;
        _resume = new Place(scene.Place, scene.TitleSet, scene.ChainNumber, part, at,
            [.. Enumerable.Range(DvdMachine.Title, 5).Select(machine.System)]);
    }

    private void Resume()
    {
        if (_resume is not { } place || disc.Video(place.TitleSet, place.Chain) is not { } chain)
        {
            Scene = null;
            return;
        }
        _resume = null;
        for (var i = 0; i < place.Registers.Length; i++) machine.SetSystem(DvdMachine.Title + i, place.Registers[i]);
        Scene = new DvdScene { Place = DvdPlace.Video, TitleSet = place.TitleSet, ChainNumber = place.Chain, Chain = chain, FirstPart = 1, LastPart = 0 };
        Play(place.Part, place.At);
    }
}
