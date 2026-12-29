using System.Runtime.InteropServices;
using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.Core.Tests;

/// <summary>
/// DVD menus, on a small made-up disc (scripts/make-test-menu-dvd.sh says what it does): a yellow
/// opening, a still magenta title menu, a cyan scene menu that goes round, and a film that is red
/// then green.
/// </summary>
public sealed class DvdMenuTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Discs", "menu-disc");

    // The middles of the three buttons.
    private static readonly (int X, int Y) First = (200, 330), Second = (520, 330), Third = (360, 425);

    [Fact]
    public void TheDiscPlaysItsOwnOpeningThenItsMenusAsItSays()
    {
        var disc = DvdStructure.Read(Folder)!;
        var navigator = new DvdNavigator(disc, new DvdMachine());

        navigator.Start();
        Assert.Equal((DvdPlace.Video, 1, 1), (navigator.Scene!.Place, navigator.Scene.TitleSet, navigator.Scene.Title));
        navigator.Finished();
        Assert.Equal((DvdPlace.TitleMenu, 255), (navigator.Scene!.Place, navigator.Scene.Still));

        var title = Art(disc, navigator).Buttons!;
        Assert.Equal(2, title.Buttons.Count);
        Assert.True(navigator.Press(title[2]!.Command));
        Assert.Equal((DvdPlace.SetMenu, 2, 0), (navigator.Scene!.Place, navigator.Scene.TitleSet, navigator.Scene.Still));
        var scenes = Art(disc, navigator).Buttons!;
        navigator.Finished(); // and round again
        Assert.Equal(DvdPlace.SetMenu, navigator.Scene!.Place);

        Assert.True(navigator.Press(scenes[2]!.Command));
        var film = navigator.Scene!;
        Assert.Equal((DvdPlace.Video, 2, 2), (film.Place, film.TitleSet, film.Title));
        Assert.InRange(film.From.TotalSeconds, 5.5, 6.5);
        Assert.Equal(2, DvdDisc.Stretch(disc, film).Chapters.Count);
        Assert.Equal(["en"], DvdDisc.Stretch(disc, film).Audio);

        // The remote control's menu button, and back to the same place.
        Assert.True(navigator.DiscMenu(TimeSpan.FromSeconds(3)));
        Assert.Equal(DvdPlace.SetMenu, navigator.Scene!.Place);
        Assert.True(navigator.DiscMenu());
        Assert.Equal((DvdPlace.Video, TimeSpan.FromSeconds(3)), (navigator.Scene!.Place, navigator.Scene.From));

        navigator.Finished();
        Assert.Equal(DvdPlace.TitleMenu, navigator.Scene!.Place);
        Assert.True(navigator.Press(title[1]!.Command));
        Assert.Equal((DvdPlace.Video, TimeSpan.Zero), (navigator.Scene!.Place, navigator.Scene.From));
    }

    [Fact]
    public void AMenuSaysWhereItsButtonsAreAndOnlyTheChosenOneLights()
    {
        var disc = DvdStructure.Read(Folder)!;
        var navigator = new DvdNavigator(disc, new DvdMachine());
        navigator.Start();
        navigator.Finished();

        var (buttons, picture) = Art(disc, navigator);

        var one = buttons![1]!;
        Assert.Equal((100, 300, 300, 360), (one.Left, one.Top, one.Right, one.Bottom));
        Assert.Equal((2, 2), (one.ToLeft, one.ToRight));
        var layer = DvdMenuArt.Draw(720, 480, navigator.Scene!.Chain.Palette, picture!, buttons, chosen: 1);
        int At((int X, int Y) place, int part) => layer[(place.Y * 720 + place.X) * 4 + part];
        Assert.Equal((255, 255, 0, 255), (At(First, 2), At(First, 1), At(First, 0) > 8 ? At(First, 0) : 0, At(First, 3)));
        Assert.Equal(0, At(Second, 3));
        Assert.Equal(0, At((10, 10), 3));
    }

    [Fact]
    public void WhatIsNotADvdGivesNothing()
    {
        Assert.Null(DvdStructure.Read(AppContext.BaseDirectory));
        var damaged = Directory.CreateTempSubdirectory("rmp-dvd-damaged-").FullName;
        try
        {
            var index = File.ReadAllBytes(Path.Combine(Folder, "VIDEO_TS", "VIDEO_TS.IFO"));
            var videos = Directory.CreateDirectory(Path.Combine(damaged, "VIDEO_TS")).FullName;
            // Wherever the index is cut short or scrambled, reading and moving about come to no harm.
            var random = new Random(1);
            for (var round = 0; round < 300; round++)
            {
                var bad = index.ToArray();
                for (var i = 0; i < 40; i++) bad[random.Next(0x60, bad.Length)] = (byte)random.Next(256);
                File.WriteAllBytes(Path.Combine(videos, "VIDEO_TS.IFO"), round % 3 == 0 ? bad[..random.Next(2048, bad.Length)] : bad);
                if (DvdStructure.Read(damaged) is not { } disc) continue;
                var navigator = new DvdNavigator(disc, new DvdMachine(random: random));
                navigator.Start();
                for (var move = 0; move < 20; move++) navigator.Finished();
            }
        }
        finally { Directory.Delete(damaged, recursive: true); }
    }

    [Fact]
    public async Task ThePlayerGoesFromTheOpeningThroughTheMenusToTheSceneChosenAndBack()
    {
        using var engine = new PlayerEngine("--aout=dummy");

        engine.Open(DvdAddress.Address(Folder, 0));
        await Until(() => Colour(engine) == "yellow");
        await Until(() => Colour(engine) == "magenta" && engine.Menu?.Buttons is not null);
        Assert.True(engine.DiscWaits);
        Assert.Equal(1, engine.Menu!.Chosen);
        // A still menu stays where it is, and that is not the end of the disc.
        await Task.Delay(2000);
        Assert.Equal(PlayerState.Playing, engine.State);
        Assert.Equal(TimeSpan.Zero, engine.Duration);

        engine.MoveInMenu(MenuArrow.Right);
        Assert.Equal(2, engine.Menu!.Chosen);
        engine.PressMenu();
        await Until(() => Colour(engine) == "cyan" && engine.Menu?.Buttons?.Buttons.Count == 3);
        // The scene menu goes round.
        await Task.Delay(5000);
        await Until(() => Colour(engine) == "cyan" && engine.Menu?.Buttons is not null);

        Assert.True(engine.PointAtMenu(Third.X, Third.Y));
        Assert.Equal(3, engine.Menu!.Chosen);
        engine.ClickMenu(Second.X, Second.Y);
        await Until(() => Colour(engine) == "green");
        Assert.Null(engine.Menu);
        Assert.False(engine.DiscWaits);
        Assert.InRange(engine.Position.TotalSeconds, 5, 9);
        Assert.InRange(engine.Duration.TotalSeconds, 11, 13);

        engine.OpenDiscMenu();
        await Until(() => Colour(engine) == "cyan" && engine.Menu is not null);
        engine.OpenDiscMenu();
        await Until(() => Colour(engine) == "green");
        Assert.InRange(engine.Position.TotalSeconds, 5, 11);

        // The film's end leads back to the title menu, where the disc says.
        await Until(() => Colour(engine) == "magenta" && engine.Menu is not null);
        Assert.Equal(PlayerState.Playing, engine.State);
        engine.ClickMenu(First.X, First.Y);
        await Until(() => Colour(engine) == "red");

        engine.Stop();
        Assert.Null(engine.Menu);
        Assert.False(engine.OnDiscWithMenus);
    }

    private static (DvdButtons? Buttons, DvdPicture? Picture) Art(DvdStructure disc, DvdNavigator navigator)
    {
        using var stream = new DvdTitleStream(disc.Folder, DvdDisc.Stretch(disc, navigator.Scene!));
        return DvdMenuArt.Read(stream);
    }

    private static string Colour(PlayerEngine engine)
    {
        var found = "";
        engine.Video.TryRead((pixels, width, height) =>
        {
            // Near a corner, where no button is.
            var at = (40 * width + 40) * 4;
            bool b = Marshal.ReadByte(pixels, at) > 150, g = Marshal.ReadByte(pixels, at + 1) > 150, r = Marshal.ReadByte(pixels, at + 2) > 150;
            found = (r, g, b) switch
            {
                (true, true, false) => "yellow",
                (true, false, true) => "magenta",
                (false, true, true) => "cyan",
                (true, false, false) => "red",
                _ => Marshal.ReadByte(pixels, at + 1) > 90 && !r && !b ? "green" : ""
            };
        });
        return found;
    }

    private static async Task Until(Func<bool> condition)
    {
        var end = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            await Task.Delay(20);
        }
    }
}
