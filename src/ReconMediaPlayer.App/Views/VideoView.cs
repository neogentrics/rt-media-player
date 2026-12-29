using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using ReconMediaPlayer.Core.Discs;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.App.Views;

/// <summary>Draws the engine's frames, keeping the picture's shape, and over them a disc's menu,
/// which the mouse can point at and click.</summary>
public sealed class VideoView : Control
{
    private PlayerEngine? _engine;
    private WriteableBitmap? _bitmap;
    private double _pixelAspect = 1;
    private int _pending;
    // A disc menu's own picture, with the chosen button lit.
    private WriteableBitmap? _menu;
    private static readonly Cursor Hand = new(StandardCursorType.Hand);

    public event Action? FrameShown;

    public void Attach(PlayerEngine engine)
    {
        _engine = engine;
        engine.Video.FrameReady += OnFrame;
        engine.MenuChanged += OnMenu;
    }

    /// <summary>For a view that goes away before the engine does.</summary>
    public void Detach()
    {
        if (_engine is not null)
        {
            _engine.Video.FrameReady -= OnFrame;
            _engine.MenuChanged -= OnMenu;
        }
        _engine = null;
    }

    private void OnFrame()
    {
        // If the window is busy, skip frames rather than queue them up.
        if (Interlocked.Exchange(ref _pending, 1) == 0)
            Dispatcher.UIThread.Post(CopyFrame, DispatcherPriority.Render);
    }

    private void OnMenu() => Dispatcher.UIThread.Post(DrawMenu);

    private unsafe void DrawMenu()
    {
        _menu = null;
        Cursor = Cursor.Default;
        if (_engine?.Menu is { Picture: { } picture } menu)
        {
            // Menus are stored at the video's own size; before a frame has come, it is told from the picture.
            var width = _bitmap?.PixelSize.Width ?? 720;
            var height = _bitmap?.PixelSize.Height ?? (picture.Top + picture.Height > 480 ? 576 : 480);
            var layer = DvdMenuArt.Draw(width, height, menu.Palette, picture, menu.Buttons, menu.Chosen);
            _menu = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Unpremul);
            using var target = _menu.Lock();
            for (var y = 0; y < height; y++)
                fixed (byte* row = &layer[y * width * 4])
                    Buffer.MemoryCopy(row, (byte*)target.Address + y * target.RowBytes, width * 4, width * 4);
        }
        InvalidateVisual();
    }

    // Where in the picture's own pixels a place on the screen is; null outside the picture.
    private (int X, int Y)? InPicture(Point at)
    {
        if (_bitmap is null) return null;
        var drawn = Drawn();
        if (!drawn.Contains(at) || drawn.Width <= 0 || drawn.Height <= 0) return null;
        return ((int)((at.X - drawn.X) / drawn.Width * _bitmap.PixelSize.Width),
            (int)((at.Y - drawn.Y) / drawn.Height * _bitmap.PixelSize.Height));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var on = _engine?.Menu is not null && InPicture(e.GetPosition(this)) is var (x, y) && _engine.PointAtMenu(x, y);
        Cursor = on ? Hand : Cursor.Default;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_engine is not { DiscWaits: true } || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            InPicture(e.GetPosition(this)) is not var (x, y)) return;
        _engine.ClickMenu(x, y);
        e.Handled = true;
    }

    public void Clear()
    {
        _menu = null;
        _bitmap = null;
        InvalidateVisual();
    }

    private unsafe void CopyFrame()
    {
        Interlocked.Exchange(ref _pending, 0);
        if (_engine is null || _engine.State is PlayerState.Stopped) return;

        var shown = _engine.Video.TryRead((pixels, width, height) =>
        {
            if (_bitmap is null || _bitmap.PixelSize.Width != width || _bitmap.PixelSize.Height != height)
            {
                _bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96),
                    PixelFormat.Bgra8888, AlphaFormat.Opaque);
                _pixelAspect = _engine.PixelAspect;
            }
            using var target = _bitmap.Lock();
            var rowBytes = width * 4;
            for (var y = 0; y < height; y++)
            {
                Buffer.MemoryCopy((byte*)pixels + y * rowBytes, (byte*)target.Address + y * target.RowBytes,
                    rowBytes, rowBytes);
            }
        });

        if (!shown) return;
        InvalidateVisual();
        FrameShown?.Invoke();
    }

    public override void Render(DrawingContext context)
    {
        // With nothing to show, the stage behind (and the title on it) is seen through.
        if (_bitmap is null) return;
        context.FillRectangle(Brushes.Black, new Rect(Bounds.Size));

        var drawn = Drawn();
        context.DrawImage(_bitmap, drawn);
        if (_menu is not null) context.DrawImage(_menu, drawn);
    }

    private Rect Drawn()
    {
        var size = new Size(_bitmap!.PixelSize.Width * _pixelAspect, _bitmap.PixelSize.Height);
        var scale = Math.Min(Bounds.Width / size.Width, Bounds.Height / size.Height);
        var drawn = size * scale;
        return new Rect((Bounds.Width - drawn.Width) / 2, (Bounds.Height - drawn.Height) / 2, drawn.Width, drawn.Height);
    }
}
