using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using ReconMediaPlayer.Core.Playback;

namespace ReconMediaPlayer.App.Views;

/// <summary>Draws the engine's frames, keeping the picture's shape.</summary>
public sealed class VideoView : Control
{
    private PlayerEngine? _engine;
    private WriteableBitmap? _bitmap;
    private double _pixelAspect = 1;
    private int _pending;

    public event Action? FrameShown;

    public void Attach(PlayerEngine engine)
    {
        _engine = engine;
        engine.Video.FrameReady += OnFrame;
    }

    /// <summary>For a view that goes away before the engine does.</summary>
    public void Detach()
    {
        if (_engine is not null) _engine.Video.FrameReady -= OnFrame;
        _engine = null;
    }

    private void OnFrame()
    {
        // If the window is busy, skip frames rather than queue them up.
        if (Interlocked.Exchange(ref _pending, 1) == 0)
            Dispatcher.UIThread.Post(CopyFrame, DispatcherPriority.Render);
    }

    public void Clear()
    {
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

        var size = new Size(_bitmap.PixelSize.Width * _pixelAspect, _bitmap.PixelSize.Height);
        var scale = Math.Min(Bounds.Width / size.Width, Bounds.Height / size.Height);
        var drawn = size * scale;
        context.DrawImage(_bitmap, new Rect(
            (Bounds.Width - drawn.Width) / 2, (Bounds.Height - drawn.Height) / 2, drawn.Width, drawn.Height));
    }
}
