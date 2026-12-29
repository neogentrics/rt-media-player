using ReconMediaPlayer.Core.Discs;

namespace ReconMediaPlayer.Core.Tests;

/// <summary>The commands on a DVD, one kind at a time.</summary>
public sealed class DvdMachineTests
{
    private readonly DvdMachine _machine = new();

    // Set register from a number: 71 00 00 0r vv vv 00 00.
    private static ulong Set(int register, int value) => Command(0x71, 0, 0, register, value >> 8, value, 0, 0);
    private static ulong Add(int register, int value) => Command(0x73, 0, 0, register, value >> 8, value, 0, 0);

    private static ulong Command(params int[] bytes) => bytes.Aggregate(0UL, (all, b) => all << 8 | (byte)b);

    [Fact]
    public void ArithmeticStopsAtTheEndsAndSwapExchanges()
    {
        _machine.Run([Set(1, 65000), Add(1, 1000), Set(2, 7), Command(0x74, 0, 0, 2, 0, 9, 0, 0)]);

        Assert.Equal(65535, _machine.General(1));
        Assert.Equal(0, _machine.General(2));

        // Swap register 3 with register 1.
        _machine.Run([Set(3, 4), Command(0x62, 0, 0, 3, 0, 1, 0, 0)]);
        Assert.Equal((65535, 4), (_machine.General(3), _machine.General(1)));
    }

    [Fact]
    public void AComparisonDecidesWhetherAJumpIsTaken()
    {
        _machine.Run([Set(0, 5)]);

        // Jump to title 2 if register 0 equals register 1.
        var jump = Command(0x30, 0x22, 0, 0, 0, 2, 0, 1);
        Assert.Null(_machine.Run(jump));
        _machine.Run([Set(1, 5)]);
        Assert.Equal(new DvdGo(DvdGoKind.Title) { Number = 2 }, _machine.Run(jump));
    }

    [Fact]
    public void JumpsAndCallsSayWhereToGo()
    {
        Assert.Equal(new DvdGo(DvdGoKind.Exit), _machine.Run(Command(0x30, 0x01, 0, 0, 0, 0, 0, 0)));
        Assert.Equal(new DvdGo(DvdGoKind.SetChapter) { InSet = 1, Number = 2 }, _machine.Run(Command(0x30, 0x05, 0, 2, 0, 1, 0, 0)));
        Assert.Equal(new DvdGo(DvdGoKind.TitleMenu) { Menu = 2 }, _machine.Run(Command(0x30, 0x06, 0, 0, 0, 0x42, 0, 0)));
        Assert.Equal(new DvdGo(DvdGoKind.SetMenu) { TitleSet = 2, InSet = 1, Menu = 3 }, _machine.Run(Command(0x30, 0x06, 0, 1, 2, 0x83, 0, 0)));
        Assert.Equal(new DvdGo(DvdGoKind.TitleMenu) { Call = true, ResumePart = 4, Menu = 2 }, _machine.Run(Command(0x30, 0x08, 0, 0, 4, 0x42, 0, 0)));
        Assert.Equal(new DvdGo(DvdGoKind.ManagerChain) { Number = 7 }, _machine.Run(Command(0x30, 0x06, 0, 7, 0, 0xC0, 0, 0)));
    }

    [Fact]
    public void LinksMoveAboutAndCanChooseAButton()
    {
        Assert.Equal(new DvdGo(DvdGoKind.Chain) { Number = 3 }, _machine.Run(Command(0x20, 0x04, 0, 0, 0, 0, 0, 3)));
        Assert.Equal(new DvdGo(DvdGoKind.Chapter) { Number = 5, Button = 2 }, _machine.Run(Command(0x20, 0x05, 0, 0, 0, 0, 0x08, 5)));
        Assert.Equal(new DvdGo(DvdGoKind.Resume), _machine.Run(Command(0x20, 0x01, 0, 0, 0, 0, 0, 0x10)));

        // "Link nowhere" only moves the light.
        Assert.Null(_machine.Run(Command(0x20, 0x01, 0, 0, 0, 0, 0x0C, 0)));
        Assert.Equal(3, _machine.HighlightedButton);
    }

    [Fact]
    public void SoundAndSubtitlesAreOnlySetWhenTheirFlagSaysSo()
    {
        Assert.False(_machine.SoundChosen);

        // Sound 1; the subtitle byte has no flag.
        _machine.Run(Command(0x51, 0, 0, 0x81, 0x05, 0, 0, 0));

        Assert.True(_machine.SoundChosen);
        Assert.False(_machine.SubtitleChosen);
        Assert.Equal(1, _machine.System(DvdMachine.SoundTrack));
    }

    [Fact]
    public void GotoAndBreakRunTheListAsWrittenAndALoopWithoutEndIsLeft()
    {
        // 1: go to line 3.  2: never.  3: set register 2.  4: break.  5: never.
        _machine.Run([Command(0, 1, 0, 0, 0, 0, 0, 3), Set(1, 1), Set(2, 2), Command(0, 2, 0, 0, 0, 0, 0, 0), Set(3, 3)]);
        Assert.Equal((0, 2, 0), (_machine.General(1), _machine.General(2), _machine.General(3)));

        Assert.Null(_machine.Run([Command(0, 1, 0, 0, 0, 0, 0, 1)]));
    }

    [Fact]
    public void ARegisterSetToCountCountsSeconds()
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var machine = new DvdMachine(now: () => now);

        // Set register 4 to 10, counting.
        machine.Run(Command(0x53, 0, 0, 10, 0, 0x84, 0, 0));
        now = now.AddSeconds(5);

        Assert.Equal(15, machine.General(4));
    }
}
