namespace ReconMediaPlayer.Core.Queue;

/// <summary>Name order the way a person counts: "Chapter 2" before "Chapter 10".</summary>
public sealed class NaturalOrder : IComparer<string>
{
    public static NaturalOrder Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        if (x is null || y is null) return string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase);
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            var a = Run(x, ref i, out var aNumber);
            var b = Run(y, ref j, out var bNumber);
            int order;
            if (aNumber && bNumber)
            {
                var s = a.TrimStart('0');
                var t = b.TrimStart('0');
                order = s.Length != t.Length ? s.Length.CompareTo(t.Length) : string.CompareOrdinal(s.ToString(), t.ToString());
            }
            else order = a.CompareTo(b, StringComparison.CurrentCultureIgnoreCase);
            if (order != 0) return order;
        }
        var rest = (x.Length - i).CompareTo(y.Length - j);
        return rest != 0 ? rest : string.Compare(x, y, StringComparison.OrdinalIgnoreCase);
    }

    // The next run of digits, or of anything else.
    private static ReadOnlySpan<char> Run(string text, ref int at, out bool number)
    {
        var from = at;
        number = char.IsAsciiDigit(text[at]);
        while (at < text.Length && char.IsAsciiDigit(text[at]) == number) at++;
        return text.AsSpan(from, at - from);
    }
}
