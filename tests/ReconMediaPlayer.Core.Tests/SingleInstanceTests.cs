using System.Collections.Concurrent;
using System.Xml.Linq;
using ReconMediaPlayer.Core.Suite;
using ReconMediaPlayer.Core.Windows;

namespace ReconMediaPlayer.Core.Tests;

public sealed class SingleInstanceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("rmp-one-").FullName;
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void ASecondCopyHandsItsFilesToTheFirst()
    {
        var song = Path.Combine(_folder, "a song.mp3");
        Assert.True(SingleInstance.Claim(_folder, out var first));
        using (first)
        {
            Assert.False(SingleInstance.Claim(_folder, out var second));
            Assert.Null(second);

            var got = new BlockingCollection<IReadOnlyList<string>>();
            // Before the window is up: kept, and given once something listens.
            Assert.True(SingleInstance.HandOver(_folder, [song], Wait));
            first!.Listen(got.Add);
            Assert.Equal([song], Take(got));

            // A second one, with a path as typed: the first gets it whole.
            Assert.True(SingleInstance.HandOver(_folder, ["b.mp3"], Wait));
            Assert.Equal([Path.GetFullPath("b.mp3")], Take(got));

            // Started again with nothing: only asked to come to the front.
            Assert.True(SingleInstance.HandOver(_folder, [], Wait));
            Assert.Empty(Take(got));
        }
        Assert.True(SingleInstance.Claim(_folder, out var later));
        later!.Dispose();
    }

    [Fact]
    public void ManyStartedAtOnceAreAllHeard()
    {
        Assert.True(SingleInstance.Claim(_folder, out var first));
        using (first)
        {
            var got = new ConcurrentBag<string>();
            first!.Listen(paths => { foreach (var path in paths) got.Add(Path.GetFileName(path)); });
            var names = Enumerable.Range(0, 20).Select(i => $"{i:00}.mp3").ToArray();
            var taken = new ConcurrentBag<bool>();
            var copies = names.Select(n => new Thread(() => taken.Add(SingleInstance.HandOver(_folder, [n], Wait)))).ToList();
            copies.ForEach(t => t.Start());
            copies.ForEach(t => t.Join());

            Assert.Equal(20, taken.Count(ok => ok));
            Assert.Equal(names, got.Order());
        }
    }

    [Fact]
    public void AnotherFolderIsAnotherPlayer()
    {
        var other = Path.Combine(_folder, "other");
        Assert.True(SingleInstance.Claim(_folder, out var first));
        Assert.True(SingleInstance.Claim(other, out var second));
        first!.Dispose();
        second!.Dispose();
    }

    [Fact]
    public void WithNoneRunningNothingIsHandedOver() =>
        Assert.False(SingleInstance.HandOver(_folder, ["a.mp3"], TimeSpan.FromMilliseconds(300)));

    [Fact]
    public void AMacOffersTheSameKindsAsWindows()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "build", "mac-info.plist")))
            folder = folder.Parent;
        var plist = XDocument.Load(Path.Combine(folder!.FullName, "build", "mac-info.plist"),
            LoadOptions.None);
        var key = plist.Descendants("key").Single(k => k.Value == "CFBundleTypeExtensions");
        var listed = ((XElement)key.NextNode!).Elements("string").Select(s => "." + s.Value);

        Assert.Equal(OpenWith.Types.Order(), listed.Order());
    }

    private static IReadOnlyList<string> Take(BlockingCollection<IReadOnlyList<string>> from)
    {
        Assert.True(from.TryTake(out var paths, Wait), "Nothing arrived");
        return paths!;
    }
}
