namespace ReconMediaPlayer.Core.Skins;

/// <summary>The outline of a skin's window, from how see-through its background is.</summary>
public static class SkinShape
{
    /// <summary>
    /// The drawn parts of a picture as rectangles one row high, scaled to the window. A pixel that
    /// is nearly invisible doesn't count: a click there belongs to what is behind.
    /// </summary>
    public static IReadOnlyList<(int Left, int Top, int Right, int Bottom)> Rows(
        Func<int, int, byte> alpha, int width, int height, double scale)
    {
        List<(int, int, int, int)> rows = [];
        for (var y = 0; y < height; y++)
        {
            var from = -1;
            for (var x = 0; x <= width; x++)
            {
                var drawn = x < width && alpha(x, y) >= 16;
                if (drawn && from < 0) from = x;
                else if (!drawn && from >= 0)
                {
                    rows.Add(((int)Math.Floor(from * scale), (int)Math.Floor(y * scale),
                        (int)Math.Ceiling(x * scale), (int)Math.Ceiling((y + 1) * scale)));
                    from = -1;
                }
            }
        }
        return rows;
    }
}
