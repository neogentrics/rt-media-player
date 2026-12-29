using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using ReconMediaPlayer.Core.Visuals;

namespace ReconMediaPlayer.App.Views;

public enum VisualStyle
{
    Bars,
    Scope,
    Flow
}

/// <summary>Draws the sound: bars, a scope, or rings that flow with it. Still in calm mode.</summary>
public sealed class VisualiserView : Control
{
    private const int Fall = 14; // of 255, each thirtieth of a second
    private static readonly IBrush[] BarColours =
        [.. Enumerable.Range(0, Spectrum.Bands).Select(i => Solid(i / (Spectrum.Bands - 1.0)))];
    private static readonly IBrush[] RingColours = [Solid(0), Solid(1.0 / 3), Solid(2.0 / 3)];
    private static readonly IBrush LineColours = Across();
    private readonly VisualFeed _feed;
    private readonly Func<VisualStyle> _style;
    private readonly Func<bool> _calm;
    private readonly Func<IBrush> _colour;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private sbyte[] _wave = VisualFrame.Silence.Wave;
    private double _turn, _previewed;
    private bool _still;

    public VisualiserView(VisualFeed feed, Func<VisualStyle> style, Func<bool> calm, Func<IBrush> colour)
    {
        (_feed, _style, _calm, _colour) = (feed, style, calm, colour);
        ClipToBounds = true;
        IsHitTestVisible = false;
        _timer.Tick += (_, _) => Tick();
    }

    /// <summary>The height of each bar as drawn, 0 to 255.</summary>
    public byte[] Shown { get; } = new byte[Spectrum.Bands];

    /// <summary>True while a made-up sound is to be drawn, to show the style with no music.</summary>
    public Func<bool> Preview { get; init; } = () => false;

    /// <summary>True to draw in the visualiser's own colours instead of the one given.</summary>
    public Func<bool> Several { get; init; } = () => false;

    private static ImmutableSolidColorBrush Solid(double place)
    {
        var c = VisualColours.At(place);
        return new ImmutableSolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
    }

    // Left to right over whatever it paints.
    private static ImmutableLinearGradientBrush Across()
    {
        var count = VisualColours.Several.Count;
        var stops = VisualColours.Several.Select((c, i) =>
            new ImmutableGradientStop((double)i / (count - 1), Color.FromRgb(c.R, c.G, c.B))).ToList();
        return new ImmutableLinearGradientBrush(stops,
            startPoint: new RelativePoint(0, 0.5, RelativeUnit.Relative), endPoint: new RelativePoint(1, 0.5, RelativeUnit.Relative));
    }

    /// <summary>One step of the movement.</summary>
    public void Tick()
    {
        if (_calm())
        {
            if (_still) return;
            _still = true;
            Array.Clear(Shown);
            _wave = VisualFrame.Silence.Wave;
            _turn = 0;
        }
        else
        {
            _still = false;
            var frame = Preview() ? VisualFrame.Preview(_previewed += 0.033) : _feed.Now();
            for (var i = 0; i < Shown.Length; i++) Shown[i] = (byte)Math.Max(frame.Levels[i], Shown[i] - Fall);
            _wave = frame.Wave;
            _turn += 0.004 + Shown.Average(b => (double)b) / 255 * 0.02;
        }
        InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _feed.Watch();
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
        _feed.Leave();
    }

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        if (width < 1 || height < 1) return;
        var several = Several();
        var colour = _colour();
        switch (_style())
        {
            case VisualStyle.Bars:
                Bars(context, i => several ? BarColours[i] : colour, width, height);
                break;
            case VisualStyle.Scope:
                Scope(context, several ? LineColours : colour, width, height);
                break;
            default:
                // Rings of one colour are told apart by how faint they are; rings of their own colours needn't be.
                Flow(context, ring => several ? (RingColours[ring], 1) : (colour, 1 - ring * 0.28), width, height);
                break;
        }
    }

    private void Bars(DrawingContext context, Func<int, IBrush> colour, double width, double height)
    {
        var each = width / Shown.Length;
        var bar = Math.Max(1, each * 0.72);
        for (var i = 0; i < Shown.Length; i++)
        {
            // A sliver stays in silence, so the row is still there to see.
            var tall = Math.Max(2, Shown[i] / 255.0 * height);
            context.FillRectangle(colour(i), new Rect(i * each + (each - bar) / 2, height - tall, bar, tall), (float)Math.Min(2, bar / 2));
        }
    }

    private void Scope(DrawingContext context, IBrush colour, double width, double height)
    {
        var line = new StreamGeometry();
        using (var to = line.Open())
        {
            Point At(int i) => new(i * width / (_wave.Length - 1), height / 2 - _wave[i] / 127.0 * height * 0.48);
            to.BeginFigure(At(0), false);
            for (var i = 1; i < _wave.Length; i++) to.LineTo(At(i));
            to.EndFigure(false);
        }
        context.DrawGeometry(null, new Pen(colour, Math.Clamp(height / 90, 1.2, 3), lineJoin: PenLineJoin.Round), line);
    }

    // Three rings, each pushed out by its own part of the range, turning with the loudness.
    private void Flow(DrawingContext context, Func<int, (IBrush Colour, double Strength)> look, double width, double height)
    {
        var centre = new Point(width / 2, height / 2);
        var size = Math.Min(width, height) / 2;
        const int points = 72, each = Spectrum.Bands / 3;
        for (var ring = 0; ring < 3; ring++)
        {
            var shape = new StreamGeometry();
            using (var to = shape.Open())
            {
                for (var i = 0; i <= points; i++)
                {
                    var round = 2 * Math.PI * i / points;
                    // Out and back over the ring's bands, so the ends meet.
                    var place = Math.Abs(2.0 * i / points - 1) * (each - 1);
                    var low = ring * each + (int)place;
                    var high = Math.Min(low + 1, ring * each + each - 1);
                    var level = (Shown[low] + (Shown[high] - Shown[low]) * (place % 1)) / 255;
                    var reach = size * (0.22 + 0.2 * ring + 0.3 * level);
                    var angle = round + _turn * (ring == 1 ? -1.6 : 1 + ring * 0.3);
                    var point = new Point(centre.X + Math.Cos(angle) * reach, centre.Y + Math.Sin(angle) * reach);
                    if (i == 0) to.BeginFigure(point, false);
                    else to.LineTo(point);
                }
                to.EndFigure(true);
            }
            var (colour, strength) = look(ring);
            using (context.PushOpacity(strength))
                context.DrawGeometry(null, new Pen(colour, Math.Clamp(size / 60, 1, 4), lineJoin: PenLineJoin.Round), shape);
        }
    }
}
