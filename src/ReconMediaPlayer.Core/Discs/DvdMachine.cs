namespace ReconMediaPlayer.Core.Discs;

/// <summary>Where a command says to go.</summary>
public enum DvdGoKind
{
    // Inside the chain now playing.
    TopPart, NextPart, PreviousPart, TopProgram, NextProgram, PreviousProgram, TopChain, NextChain, PreviousChain, UpChain,
    TailChain, Resume,
    // To a numbered place.
    Chain, Chapter, Program, Part,
    Title, SetTitle, SetChapter, FirstPlay, TitleMenu, SetMenu, ManagerChain, Exit
}

/// <param name="Button">The button to have highlighted on arriving, or 0 to leave it.</param>
/// <param name="Call">Remember where we were, to come back to.</param>
/// <param name="ResumePart">With a call: the part to come back to, or 0 for the one playing.</param>
public sealed record DvdGo(DvdGoKind Kind)
{
    public int Number { get; init; }
    public int TitleSet { get; init; }
    public int InSet { get; init; }
    public int Menu { get; init; }
    public int Button { get; init; }
    public bool Call { get; init; }
    public int ResumePart { get; init; }
}

/// <summary>
/// The small computer every DVD player has: sixteen numbers the disc may use as it likes, some
/// that describe the player, and the eight-byte commands that work on them. Written from public
/// descriptions of the command set.
/// </summary>
public sealed class DvdMachine
{
    public const int SoundTrack = 1, SubtitleTrack = 2, Angle = 3, Title = 4, SetTitle = 5, Chain = 6, Chapter = 7,
        Button = 8, TimerSeconds = 9, TimerChain = 10, MenuLanguage = 0;

    // A list of commands can jump backwards; a disc that never stops is given up on.
    private const int MostSteps = 2000;

    private readonly ushort[] _general = new ushort[16];
    // A register set to count holds when it was set, and counts the seconds from then.
    private readonly DateTime?[] _counting = new DateTime?[16];
    private readonly ushort[] _system = new ushort[24];
    private readonly Random _random;
    private readonly Func<DateTime> _now;

    /// <param name="language">The two letters of the viewer's language.</param>
    /// <param name="region">The player's region, 1 to 6.</param>
    public DvdMachine(string language = "en", string country = "US", int region = 1, Random? random = null, Func<DateTime>? now = null)
    {
        _random = random ?? Random.Shared;
        _now = now ?? (() => DateTime.UtcNow);
        var letters = language.Length == 2 ? (ushort)(language[0] << 8 | language[1]) : (ushort)('e' << 8 | 'n');
        _system[MenuLanguage] = letters;
        _system[SoundTrack] = 15;          // none chosen
        _system[SubtitleTrack] = 62;       // none chosen
        _system[Angle] = 1;
        _system[Title] = 1;
        _system[SetTitle] = 1;
        _system[Chapter] = 1;
        _system[Button] = 1 << 10;
        _system[12] = country.Length == 2 ? (ushort)(country[0] << 8 | country[1]) : (ushort)('U' << 8 | 'S');
        _system[13] = 15;                  // no parental limit
        _system[14] = 3 << 10;             // a wide screen
        _system[15] = 1 << 14 | 1 << 12 | 1 << 11 | 1 << 10;
        _system[16] = letters;             // preferred sound
        _system[18] = letters;             // preferred subtitles
        _system[20] = (ushort)(1 << (Math.Clamp(region, 1, 8) - 1));
    }

    /// <summary>The DVD region a player sold in a country would have.</summary>
    public static int RegionOf(string country) => country switch
    {
        "US" or "CA" => 1,
        "JP" or "GB" or "IE" or "FR" or "DE" or "ES" or "IT" or "NL" or "BE" or "PT" or "SE" or "NO" or "DK" or "FI"
            or "PL" or "CH" or "AT" or "GR" or "CZ" or "HU" or "RO" or "ZA" or "TR" or "IL" or "SA" or "AE" or "EG" => 2,
        "TW" or "KR" or "HK" or "TH" or "VN" or "ID" or "MY" or "PH" or "SG" => 3,
        "MX" or "BR" or "AR" or "CL" or "CO" or "PE" or "VE" or "AU" or "NZ" => 4,
        "RU" or "UA" or "IN" or "PK" or "NG" or "KE" => 5,
        "CN" => 6,
        _ => 1
    };

    public int System(int number) => _system[number];
    public void SetSystem(int number, int value) => _system[number] = (ushort)value;

    public int General(int number) => _counting[number] is { } since
        ? (int)((long)(_now() - since).TotalSeconds & 0xFFFF)
        : _general[number];

    public int HighlightedButton
    {
        get => _system[Button] >> 10;
        set => _system[Button] = (ushort)(value << 10);
    }

    /// <summary>Set when a command chose a sound or subtitle track.</summary>
    public bool SoundChosen { get; private set; }
    public bool SubtitleChosen { get; private set; }

    /// <summary>Runs a list of commands until one sends the player somewhere. Null when none does.</summary>
    public DvdGo? Run(IReadOnlyList<ulong> commands)
    {
        var at = 0;
        for (var steps = 0; at >= 0 && at < commands.Count && steps < MostSteps; steps++)
        {
            var (go, line) = Step(commands[at]);
            if (go is not null) return go;
            if (line == 0) at++;
            else if (line < 0) break;
            else at = line - 1;
        }
        return null;
    }

    /// <summary>Runs one command, as a button does.</summary>
    public DvdGo? Run(ulong command) => Step(command).Go;

    // Line: 0 goes on to the next, -1 stops the list, anything else is the line to go to.
    private (DvdGo? Go, int Line) Step(ulong command)
    {
        // Bits are numbered from 63 (the first byte's highest) down to 0.
        int Bits(int high, int count) => (int)(command >> (high - count + 1) & ((1UL << count) - 1));
        int Register(int name) => name >= 0x80 ? (name & 0x1F) < 24 ? _system[name & 0x1F] : 0 : General(name & 0x0F);
        // Sixteen bits of the command: a number itself, or the name of a register in the low half.
        int Value(bool itself, int high) => itself ? Bits(high, 16) : Register(Bits(high - 8, 8));

        var type = Bits(63, 3);
        var itself = Bits(60, 1) == 1;
        var setting = Bits(59, 4);
        var plain = Bits(55, 1) == 1;
        var compare = Bits(54, 3);
        var action = Bits(51, 4);

        bool Test(int left, int right) => compare switch
        {
            1 => (left & right) != 0,
            2 => left == right,
            3 => left != right,
            4 => left >= right,
            5 => left > right,
            6 => left <= right,
            7 => left < right,
            _ => true
        };

        switch (type)
        {
            case 0:
                if (!Test(Register(Bits(39, 8)), Value(plain, 31))) return (null, 0);
                return action switch
                {
                    1 => (null, Bits(7, 8) is var line && line > 0 ? line : -1),
                    2 => (null, -1),
                    3 => (null, Bits(7, 8) is var line && line > 0 ? line : -1), // parental level: always allowed
                    _ => (null, 0)
                };

            case 1:
                if (!itself)
                {
                    if (!Test(Register(Bits(39, 8)), Value(plain, 31))) return (null, 0);
                    return (Link(command, action), 0);
                }
                return Test(Register(Bits(15, 8)), Register(Bits(7, 8))) ? (Jump(command, action), 0) : (null, 0);

            case 2:
            {
                var met = action != 0 || Test(Register(Bits(15, 8)), Register(Bits(7, 8)));
                if (met) SetPlayer(command, setting, itself);
                return (action != 0 ? Link(command, action) : null, 0);
            }

            case 3:
            {
                var met = Test(Register(Bits(47, 8)), plain ? Bits(15, 16) : Register(Bits(7, 8)));
                if (met) Calculate(setting, Bits(35, 4), Value(itself, 31), Bits(23, 8));
                return (met && action != 0 ? Link(command, action) : null, 0);
            }

            case 4:
            {
                Calculate(setting, action, Value(itself, 47), Bits(39, 8));
                return Test(General(action), Value(plain, 31)) ? (LinkWithin(command), 0) : (null, 0);
            }

            case 5 or 6:
            {
                var met = itself
                    ? Test(Register(Bits(31, 8)), Register(Bits(23, 8)))
                    : Test(Register(Bits(39, 8)), Value(plain, 31));
                if (met) Calculate(setting, action, Value(itself, 47), Bits(39, 8));
                return met || type == 6 ? (LinkWithin(command), 0) : (null, 0);
            }

            default:
                return (null, 0);
        }
    }

    // The arithmetic commands. The other register is named for "swap", which changes it too.
    private void Calculate(int operation, int target, int value, int other)
    {
        if (operation == 0) return;
        target &= 15;
        var old = General(target);
        long result = operation switch
        {
            1 or 2 => value,
            3 => Math.Min((long)old + value, 0xFFFF),
            4 => Math.Max(old - value, 0),
            5 => Math.Min((long)old * value, 0xFFFF),
            6 => value == 0 ? 0xFFFF : old / value,
            7 => value == 0 ? 0xFFFF : old % value,
            8 => value == 0 ? 0 : _random.Next(1, value + 1),
            9 => old & value,
            10 => old | value,
            11 => old ^ value,
            _ => old
        };
        if (operation == 2 && other < 0x80) Store(other & 15, old);
        Store(target, (int)result);
    }

    private void Store(int register, int value)
    {
        if (_counting[register] is not null) _counting[register] = _now().AddSeconds(-value);
        else _general[register] = (ushort)value;
    }

    // The commands that set things about the player.
    private void SetPlayer(ulong command, int which, bool itself)
    {
        int Bits(int high, int count) => (int)(command >> (high - count + 1) & ((1UL << count) - 1));
        switch (which)
        {
            case 1: // sound, subtitle and angle, each only if its own flag is set
                for (var (stream, high) = (SoundTrack, 39); stream <= Angle; stream++, high -= 8)
                {
                    if (Bits(high, 1) == 0) continue;
                    var value = itself ? Bits(high - 1, 7) : General(Bits(high - 4, 4));
                    _system[stream] = (ushort)value;
                    SoundChosen |= stream == SoundTrack;
                    SubtitleChosen |= stream == SubtitleTrack;
                }
                break;
            case 2:
                _system[TimerSeconds] = (ushort)(itself ? Bits(47, 16) : General(Bits(35, 4)));
                _system[TimerChain] = (ushort)Bits(31, 16);
                break;
            case 3:
            {
                var register = Bits(19, 4);
                var value = itself ? Bits(47, 16) : General(Bits(35, 4));
                _counting[register] = Bits(23, 1) == 1 ? _now().AddSeconds(-value) : null;
                _general[register] = (ushort)value;
                break;
            }
            case 6:
                _system[Button] = (ushort)(itself ? Bits(31, 16) : General(Bits(19, 4)));
                break;
        }
    }

    // A move inside the chain, named by the last bytes; it can also choose a button.
    private DvdGo? LinkWithin(ulong command)
    {
        var button = (int)(command >> 10 & 0x3F);
        DvdGoKind? kind = (int)(command & 0x1F) switch
        {
            0x01 => DvdGoKind.TopPart,
            0x02 => DvdGoKind.NextPart,
            0x03 => DvdGoKind.PreviousPart,
            0x05 => DvdGoKind.TopProgram,
            0x06 => DvdGoKind.NextProgram,
            0x07 => DvdGoKind.PreviousProgram,
            0x09 => DvdGoKind.TopChain,
            0x0A => DvdGoKind.NextChain,
            0x0B => DvdGoKind.PreviousChain,
            0x0C => DvdGoKind.UpChain,
            0x0D => DvdGoKind.TailChain,
            0x10 => DvdGoKind.Resume,
            _ => null
        };
        if (kind is { } found) return new DvdGo(found) { Button = button };
        if (button != 0) HighlightedButton = button;
        return null;
    }

    private DvdGo? Link(ulong command, int action)
    {
        var low = (int)(command & 0xFFFF);
        var button = (int)(command >> 10 & 0x3F);
        return action switch
        {
            1 => LinkWithin(command),
            4 => new DvdGo(DvdGoKind.Chain) { Number = low & 0x7FFF },
            5 => new DvdGo(DvdGoKind.Chapter) { Number = low & 0x3FF, Button = button },
            6 => new DvdGo(DvdGoKind.Program) { Number = low & 0x7F, Button = button },
            7 => new DvdGo(DvdGoKind.Part) { Number = low & 0xFF, Button = button },
            _ => null
        };
    }

    private static DvdGo? Jump(ulong command, int action)
    {
        int Byte(int number) => (int)(command >> (56 - number * 8) & 0xFF);
        var pair = Byte(2) << 8 | Byte(3);
        var domain = Byte(5) >> 6;
        var menu = Byte(5) & 0x0F;
        return action switch
        {
            1 => new DvdGo(DvdGoKind.Exit),
            2 => new DvdGo(DvdGoKind.Title) { Number = Byte(5) & 0x7F },
            3 => new DvdGo(DvdGoKind.SetTitle) { InSet = Byte(5) & 0x7F },
            5 => new DvdGo(DvdGoKind.SetChapter) { InSet = Byte(5) & 0x7F, Number = pair & 0x3FF },
            6 => domain switch
            {
                0 => new DvdGo(DvdGoKind.FirstPlay),
                1 => new DvdGo(DvdGoKind.TitleMenu) { Menu = menu },
                2 => new DvdGo(DvdGoKind.SetMenu) { TitleSet = Byte(4), InSet = Byte(3), Menu = menu },
                _ => new DvdGo(DvdGoKind.ManagerChain) { Number = pair & 0x7FFF }
            },
            // A call: the same places, remembering where we were. A set menu means the one of the set playing.
            8 => domain switch
            {
                0 => new DvdGo(DvdGoKind.FirstPlay) { Call = true, ResumePart = Byte(4) },
                1 => new DvdGo(DvdGoKind.TitleMenu) { Call = true, ResumePart = Byte(4), Menu = menu },
                2 => new DvdGo(DvdGoKind.SetMenu) { Call = true, ResumePart = Byte(4), Menu = menu },
                _ => new DvdGo(DvdGoKind.ManagerChain) { Call = true, ResumePart = Byte(4), Number = pair & 0x7FFF }
            },
            _ => null
        };
    }
}
