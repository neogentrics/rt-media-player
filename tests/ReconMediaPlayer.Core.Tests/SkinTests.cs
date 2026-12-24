using System.IO.Compression;
using ReconMediaPlayer.Core.Skins;

namespace ReconMediaPlayer.Core.Tests;

public sealed class SkinTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-skin-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private const string Manifest = """{"reconskin":1,"name":"Made Up","width":200,"height":100,"background":"back.png"}""";
    private const string Layout = """{"parts":[{"kind":"button","does":"play","x":10,"y":10,"width":40,"height":40}]}""";

    // A real one-pixel PNG.
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private string Make(string manifest = Manifest, string layout = Layout, params (string Name, byte[] Data)[] more)
    {
        var path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ReconSkin.Extension);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        var all = new List<(string, byte[])>
        {
            ("manifest.json", System.Text.Encoding.UTF8.GetBytes(manifest)),
            ("layout.json", System.Text.Encoding.UTF8.GetBytes(layout))
        };
        all.AddRange(more);
        foreach (var (name, data) in all)
        {
            using var stream = zip.CreateEntry(name).Open();
            stream.Write(data);
        }
        return path;
    }

    private static string Why(string path) => Assert.Throws<SkinException>(() => ReconSkin.Load(path)).Message;

    [Fact]
    public void AGoodSkinIsRead()
    {
        var skin = ReconSkin.Load(Make(more: ("back.png", Png)));

        Assert.Equal(("Made Up", 200, 100), (skin.Name, skin.Width, skin.Height));
        Assert.Equal("play", Assert.Single(skin.Parts).Does);
        Assert.Single(skin.Pictures);
    }

    [Fact]
    public void AMissingPictureIsNamed() => Assert.Contains("back.png", Why(Make()));

    [Theory]
    [InlineData("../out.png")]
    [InlineData("/etc/out.png")]
    [InlineData("a/../../out.png")]
    [InlineData("c:\\out.png")]
    public void APathThatLeavesTheSkinIsRefused(string name) =>
        Assert.Contains("points outside", Why(Make(more: [("back.png", Png), (name, Png)])));

    [Fact]
    public void WhatIsTooLargeIsRefused()
    {
        Assert.Contains("too large when unpacked", Why(Make(more: [("back.png", Png), ("big.bin", new byte[17 * 1024 * 1024])])));
        var huge = (byte[])Png.Clone();
        huge[17] = 1; // a width of 65537
        Assert.Contains("back.png", Why(Make(more: ("back.png", huge))));
        Assert.Contains("too many files", Why(Make(more: Enumerable.Range(0, 101).Select(i => ($"{i}.txt", new byte[1])).ToArray())));
        Assert.Contains("too small or too large", Why(Make(Manifest.Replace("200", "9000"), more: ("back.png", Png))));
    }

    [Theory]
    [InlineData("""{"parts":[{"kind":"script","x":0,"y":0,"width":1,"height":1}]}""", "doesn't know")]
    [InlineData("""{"parts":[{"kind":"button","does":"delete","x":0,"y":0,"width":1,"height":1}]}""", "doesn't know")]
    [InlineData("""{"parts":[null]}""", "doesn't know")]
    [InlineData("""{"parts":[{"kind":"panel","x":150,"y":0,"width":100,"height":10}]}""", "outside its window")]
    [InlineData("""{"parts":[{"kind":"panel","x":0,"y":0,"width":10,"height":10,"fill":"url(x)"}]}""", "colour")]
    [InlineData("not json", "layout.json")]
    public void ALayoutThePlayerDoesNotKnowIsRefused(string layout, string why) =>
        Assert.Contains(why, Why(Make(layout: layout, more: ("back.png", Png))));

    [Fact]
    public void AFileThatIsNotASkinIsRefused()
    {
        var path = Path.Combine(_folder, "not.reconskin");
        File.WriteAllText(path, "not a zip");

        Assert.Contains("damaged", Why(path));
        Assert.Contains("could not be read", Why(path + ".gone"));
    }

    [Fact]
    public void AnAddedSkinIsACopyAndOnlyTheCopyIsRemoved()
    {
        var original = Make(more: ("back.png", Png));
        var shelf = new SkinShelf(Path.Combine(_folder, "data"), []);

        var id = shelf.Add(original);
        Assert.Equal(id, Assert.Single(shelf.All()).Id);
        Assert.Equal("Made Up", shelf.Load(id).Name);

        shelf.Remove(id);
        Assert.Empty(shelf.All());
        Assert.True(File.Exists(original));
        Assert.Throws<SkinException>(() => shelf.Load(id));
        Assert.Throws<SkinException>(() => shelf.Load("file:../../" + Path.GetFileName(original)));
        // A bad one is never kept.
        Assert.Throws<SkinException>(() => shelf.Add(Make()));
        Assert.Empty(shelf.All());
    }

    [Fact]
    public void TheShapeIsTheDrawnPartsScaled()
    {
        // Two rows: the first drawn in the middle, the second not at all.
        var rows = SkinShape.Rows((x, y) => (byte)(y == 0 && x is 1 or 2 ? 255 : 0), 4, 2, 2);

        Assert.Equal([(2, 0, 6, 2)], rows);
    }
}
