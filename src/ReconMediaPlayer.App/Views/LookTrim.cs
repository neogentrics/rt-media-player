using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace ReconMediaPlayer.App.Views;

public enum TrimKind
{
    None,
    /// <summary>Metallic: a screw at each end of a steel bar.</summary>
    Screws,
    /// <summary>Neon Glow: a light that runs along the top and bottom of a tube.</summary>
    Light,
    /// <summary>Retro CRT: the monitor's plastic case round the window, and its refresh band.</summary>
    Case
}

/// <summary>
/// What a look lays over a part and a fill can't describe (recon-theme v0.12.0). It takes no
/// clicks. Anything that moves stops for a person who asked for less movement, and while the
/// window is out of sight.
/// </summary>
public sealed class LookTrim : Control
{
    private const double Seconds = 7;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private DispatcherTimer? _timer;
    private TrimKind _kind;
    private Color _lamp;
    private bool _moving;

    public LookTrim() => IsHitTestVisible = false;

    public TrimKind Kind => _kind;

    /// <summary>Something here is moving just now.</summary>
    public bool Runs => _timer?.IsEnabled == true;

    public void Show(TrimKind kind, Color lamp, bool moving)
    {
        (_kind, _lamp, _moving) = (kind, lamp, moving);
        Run();
        InvalidateVisual();
    }

    private void Run()
    {
        var wanted = _moving && _kind is TrimKind.Light or TrimKind.Case && VisualRoot is not null;
        if (wanted && _timer is null)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _timer.Tick += (_, _) =>
            {
                if (IsEffectivelyVisible && VisualRoot is Window { WindowState: not WindowState.Minimized }) InvalidateVisual();
            };
        }
        if (_timer is not null) _timer.IsEnabled = wanted;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Run();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_timer is not null) _timer.IsEnabled = false;
    }

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        if (width <= 20 || height <= 10) return;
        var phase = _clock.Elapsed.TotalSeconds / Seconds % 1;
        switch (_kind)
        {
            case TrimKind.Screws:
                Screw(context, new Point(5.5, height / 2));
                Screw(context, new Point(width - 5.5, height / 2));
                break;
            case TrimKind.Light when _moving:
                // background-position from -40% to 140%, the lower light going the other way.
                var across = (width - width * .26) * (-.4 + 1.8 * phase);
                Light(context, across, 0, width * .26);
                Light(context, width * .74 - across, height, width * .26);
                break;
            case TrimKind.Case:
                Case(context, new Rect(Bounds.Size), phase);
                break;
        }
    }

    private static void Screw(DrawingContext context, Point at)
    {
        var head = new RadialGradientBrush
        {
            Center = new RelativePoint(.42, .36, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(.42, .36, RelativeUnit.Relative),
            GradientStops =
            {
                new(Colors.White, 0), new(Colors.White, .15), new(Color.FromRgb(0x7d, 0x84, 0x8c), .6), new(Color.FromRgb(0x33, 0x38, 0x3d), 1)
            }
        };
        context.DrawEllipse(head, null, at, 3.5, 3.5);
    }

    private void Light(DrawingContext context, double left, double edge, double width)
    {
        var core = Color.FromRgb((byte)((_lamp.R + 3 * 255) / 4), (byte)((_lamp.G + 3 * 255) / 4), (byte)((_lamp.B + 3 * 255) / 4));
        var glow = new RadialGradientBrush
        {
            GradientStops =
            {
                new(core, 0), new(core, .3), new(Color.FromArgb(166, _lamp.R, _lamp.G, _lamp.B), .55),
                new(Color.FromArgb(0, _lamp.R, _lamp.G, _lamp.B), 1)
            }
        };
        using (context.PushClip(new Rect(Bounds.Size)))
            context.DrawEllipse(glow, null, new Point(left + width / 2, edge), width / 2, 6);
    }

    private void Case(DrawingContext context, Rect all, double phase)
    {
        // The curve of the glass: darker towards the corners.
        context.DrawRectangle(new RadialGradientBrush
        {
            RadiusX = new RelativeScalar(.72, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(.72, RelativeUnit.Relative),
            GradientStops = { new(Colors.Transparent, .72), new(Color.FromArgb(77, 0, 0, 0), 1) }
        }, null, all);

        if (_moving)
        {
            var band = all.Height * .24;
            var top = (all.Height - band) * (-.6 + 2.2 * phase);
            context.DrawRectangle(new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new(Color.FromArgb(0, _lamp.R, _lamp.G, _lamp.B), 0), new(Color.FromArgb(18, _lamp.R, _lamp.G, _lamp.B), .5),
                    new(Color.FromArgb(0, _lamp.R, _lamp.G, _lamp.B), 1)
                }
            }, null, new Rect(0, top, all.Width, band));
        }

        var plastic = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new(Color.FromRgb(0xd3, 0xca, 0xb3), 0), new(Color.FromRgb(0xaa, 0xa1, 0x8b), .45),
                new(Color.FromRgb(0x8d, 0x85, 0x71), .75), new(Color.FromRgb(0xbd, 0xb4, 0x9d), 1)
            }
        };
        context.DrawRectangle(null, new Pen(plastic, 4), all.Deflate(2), 10, 10);
        context.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(0x1a, 0x18, 0x14)), 1), all.Deflate(4.5), 8, 8);
    }
}
