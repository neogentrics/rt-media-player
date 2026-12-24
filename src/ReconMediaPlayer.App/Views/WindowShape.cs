using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace ReconMediaPlayer.App.Views;

/// <summary>Cuts a Windows window to a shape made of rectangles.</summary>
[SupportedOSPlatform("windows")]
internal static class WindowShape
{
    private const int Or = 2;

    public static void Cut(IntPtr window, IReadOnlyList<(int Left, int Top, int Right, int Bottom)> rows)
    {
        // Nothing to show would leave a window nobody can find: leave it whole.
        if (rows.Count == 0) return;
        var region = CreateRectRgn(0, 0, 0, 0);
        foreach (var (left, top, right, bottom) in rows)
        {
            var row = CreateRectRgn(left, top, right, bottom);
            _ = CombineRgn(region, region, row, Or);
            DeleteObject(row);
        }
        // Once set, the region belongs to Windows.
        if (SetWindowRgn(window, region, true) == 0) DeleteObject(region);
    }

    /// <summary>False when the person has turned animation effects off.</summary>
    public static bool Animations() => !SystemParametersInfo(ClientAreaAnimation, 0, out var on, 0) || on != 0;

    private const int ClientAreaAnimation = 0x1042;

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(int action, int parameter, out int value, int update);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    private static extern int CombineRgn(IntPtr into, IntPtr first, IntPtr second, int mode);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr item);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
}
