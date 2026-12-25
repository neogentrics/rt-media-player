// Trial: how the player engine behaves with a home-made DVD's video. Throw-away code.
// The disc's main video is 18 seconds: 6 red, 6 green, 6 blue, each made separately, so the
// clock inside the stream starts again at each join, as on a real disc.
using System.Runtime.InteropServices;
using LibVLCSharp.Shared;
using ReconMediaPlayer.Core.Discs;

var disc = DvdDisc.Read(args[0]) ?? throw new InvalidOperationException("The disc can't be read.");
foreach (var t in disc.Titles)
    Console.WriteLine($"title {t.Number} set {t.TitleSet} length {t.Length.TotalSeconds:0.00}s chapters [{string.Join(", ", t.Chapters.Select(c => c.TotalSeconds.ToString("0.0")))}] " +
        $"cells [{string.Join(", ", t.Cells.Select(c => $"{c.FirstSector}-{c.LastSector}={c.Length.TotalSeconds:0.0}s"))}] audio [{string.Join(",", t.Audio)}] subs [{string.Join(",", t.Subtitles)}]");
var main = disc.Main;
Console.WriteLine($"main title: {main.Number}");

Core.Initialize();
using var vlc = new LibVLC("--aout=adummy", "--no-video-title-show", "--quiet");

var first = Directory.GetFiles(disc.Folder).First(f => Path.GetFileName(f).Equals($"VTS_{main.TitleSet:00}_1.VOB", StringComparison.OrdinalIgnoreCase));
Run("the VOB file as an ordinary file", () => new Media(vlc, first, FromType.FromPath), () => null);
Run("the title as one stream", () => Stream(), () => null);
Run("the title as one stream, clock not trusted", () => Stream(":no-ps-trust-timestamps"), () => null);

Media Stream(params string[] options)
{
    var input = new StreamMediaInput(new DvdTitleStream(disc, main));
    var media = new Media(vlc, input);
    foreach (var option in options) media.AddOption(option);
    return media;
}

void Run(string name, Func<Media> make, Func<object?> _)
{
    Console.WriteLine($"\n=== {name}");
    using var media = make();
    using var player = new MediaPlayer(media);
    var screen = new Screen();
    player.SetVideoFormat("RV32", 720, 480, 720 * 4);
    player.SetVideoCallbacks(screen.Lock, null, screen.Display);
    player.Play();
    Report("start", 1500);
    Console.WriteLine($"  sound tracks: {string.Join(", ", player.AudioTrackDescription.Where(d => d.Id >= 0).Select(d => d.Name))}");
    // Play across the first join.
    for (var i = 0; i < 6; i++) Report($"playing +{i + 1}", 1000);
    foreach (var (what, where) in new[] { ("position .83 (blue)", 0.83f), ("position .50 (green)", 0.50f), ("position .10 (red)", 0.10f) })
    {
        player.Position = where;
        Report($"seek {what}", 1200);
        Report("  and 1s later", 1000);
    }
    foreach (var (what, at) in new[] { ("time 15s (blue)", 15000L), ("time 8s (green)", 8000L) })
    {
        player.Time = at;
        Report($"seek {what}", 1200);
    }
    player.Position = 0.9f;
    for (var i = 0; i < 5 && player.State != VLCState.Ended; i++) Report("to the end", 1000);
    Console.WriteLine($"  state at end: {player.State}");
    player.Stop();

    void Report(string what, int wait)
    {
        Thread.Sleep(wait);
        Console.WriteLine($"  {what,-28} time {player.Time / 1000.0,7:0.00}s  length {player.Length / 1000.0,7:0.00}s  position {player.Position,6:0.000}  picture {screen.Colour}  seekable {player.IsSeekable}");
    }
}

/// <summary>Takes the pictures into memory so the colour on screen can be named.</summary>
sealed class Screen
{
    private readonly IntPtr _buffer = Marshal.AllocHGlobal(1024 * 768 * 4);
    private volatile string _colour = "none";
    public string Colour => _colour;

    public Screen()
    {
        Lock = (_, planes) => { Marshal.WriteIntPtr(planes, _buffer); return IntPtr.Zero; };
        Display = (_, _) =>
        {
            var at = (240 * 720 + 100) * 4;
            int b = Marshal.ReadByte(_buffer, at), g = Marshal.ReadByte(_buffer, at + 1), r = Marshal.ReadByte(_buffer, at + 2);
            _colour = r > 150 && g > 150 ? "yellow" : r > 120 && r > g + 40 ? "red" : g > 80 && g > r + 40 ? "green" : b > 120 && b > r + 40 ? "blue" : $"({r},{g},{b})";
        };
    }

    public MediaPlayer.LibVLCVideoLockCb Lock { get; }
    public MediaPlayer.LibVLCVideoDisplayCb Display { get; }
}
