using ReconMediaPlayer.Core.Discs;

namespace ReconMediaPlayer.Core.Tests;

public sealed class DiscContentsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-disc-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("VIDEO_TS", DiscKind.Dvd)]
    [InlineData("BDMV", DiscKind.BluRay)]
    [InlineData("bdmv", DiscKind.BluRay)]
    [InlineData("Photos", DiscKind.Data)]
    public void TheKindIsTakenFromTheFoldersOnTheDisc(string folder, DiscKind kind)
    {
        Directory.CreateDirectory(Path.Combine(_folder, folder));

        Assert.Equal(new DiscContents(kind, "A_DISC", _folder), DiscDrives.ContentsOf(_folder, "A_DISC"));
    }

    [Fact]
    public void ADiscWithNoNameHasNoneAndOneThatCannotBeReadIsUnknown()
    {
        Assert.Null(DiscDrives.ContentsOf(_folder, "")!.Name);
        Assert.Null(DiscDrives.ContentsOf(Path.Combine(_folder, "gone"), "A_DISC"));
        Assert.Null(DiscDrives.ContentsOf(null, "A_DISC"));
    }
}
