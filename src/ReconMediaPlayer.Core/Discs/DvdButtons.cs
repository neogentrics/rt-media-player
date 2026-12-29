using System.Buffers.Binary;

namespace ReconMediaPlayer.Core.Discs;

/// <summary>A place on a menu that can be chosen, in the picture's own pixels.</summary>
/// <param name="Up">The button an arrow key leads to from here, and so on.</param>
/// <param name="AtOnce">Choosing it is enough; it needs no press.</param>
/// <param name="Colours">Which of the three colour sets it lights up in, 1 to 3; 0 for none.</param>
public sealed record DvdButton(int Number, int Left, int Top, int Right, int Bottom,
    int Up, int Down, int ToLeft, int ToRight, bool AtOnce, int Colours, ulong Command)
{
    public bool Holds(int x, int y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}

/// <summary>The buttons of a menu, and how they light up.</summary>
/// <param name="First">The button the menu insists on starting with, or 0.</param>
/// <param name="Lit">For each colour set: the chosen button's colours and strengths.</param>
public sealed record DvdButtons(IReadOnlyList<DvdButton> Buttons, int First, IReadOnlyList<(int Colours, int Strengths)> Lit)
{
    public DvdButton? this[int number] => number >= 1 && number <= Buttons.Count ? Buttons[number - 1] : null;
}

/// <summary>A picture laid over the video: which of its four colours each place has, and what those are.</summary>
public sealed record DvdPicture(int Left, int Top, int Width, int Height, byte[] Pixels, int Colours, int Strengths);

/// <summary>
/// Reads from a menu's video what a player draws over it: the buttons, which the disc keeps in its
/// navigation packs, and the picture that lights them. Written from public descriptions of the format.
/// </summary>
public static class DvdMenuArt
{
    private const int Sector = DvdDisc.SectorSize;
    // A moving menu can be long; what is looked for is at its start.
    private const int MostSectors = 8 * 1024 * 1024 / Sector;

    /// <param name="stream">The picture stream wanted; the first one met is used if it isn't there.</param>
    public static (DvdButtons? Buttons, DvdPicture? Picture) Read(Stream video, int stream = 0)
    {
        DvdButtons? buttons = null;
        var gathered = new Dictionary<int, List<byte>>();
        var pictures = new Dictionary<int, DvdPicture>();
        var sector = new byte[Sector];
        for (var i = 0; i < MostSectors; i++)
        {
            if (video.ReadAtLeast(sector, Sector, throwOnEndOfStream: false) < Sector) break;
            try
            {
                buttons ??= Buttons(sector);
                if (Picture(sector) is var (id, from, length) && !pictures.ContainsKey(id))
                {
                    if (!gathered.TryGetValue(id, out var so)) gathered[id] = so = [];
                    so.AddRange(sector.AsSpan(from, length));
                    if (so.Count >= 2 && so.Count >= (so[0] << 8 | so[1]))
                    {
                        if (Decode([.. so]) is { } picture) pictures[id] = picture;
                        gathered.Remove(id);
                    }
                }
            }
            catch (Exception error) when (DvdDisc.IsBadData(error)) { }
            if (buttons is not null && pictures.ContainsKey(stream)) break;
            // Where the wanted stream isn't, another one already found will do.
            if (buttons is not null && pictures.Count > 0 && i > 512) break;
        }
        return (buttons, pictures.GetValueOrDefault(stream) ?? pictures.OrderBy(p => p.Key).Select(p => p.Value).FirstOrDefault());
    }

    // Where a sector's first packet starts, after its pack header and any system header.
    private static int Packet(ReadOnlySpan<byte> sector)
    {
        if (!sector.StartsWith<byte>([0, 0, 1, 0xBA]) || (sector[4] & 0xC0) != 0x40) return -1;
        var at = 14 + (sector[13] & 7);
        if (at + 6 <= sector.Length && sector[at..].StartsWith<byte>([0, 0, 1, 0xBB])) at += 6 + (sector[at + 4] << 8 | sector[at + 5]);
        return at + 9 <= sector.Length && sector[at..].StartsWith<byte>([0, 0, 1]) ? at : -1;
    }

    // Which picture stream a sector carries a piece of, and where the piece is.
    private static (int Stream, int From, int Length)? Picture(ReadOnlySpan<byte> sector)
    {
        if (Packet(sector) is not (>= 0 and var at) || sector[at + 3] != 0xBD) return null;
        var data = at + 9 + sector[at + 8];
        var end = Math.Min(at + 6 + (sector[at + 4] << 8 | sector[at + 5]), sector.Length);
        if (data >= end || sector[data] is < 0x20 or > 0x3F) return null;
        return (sector[data] - 0x20, data + 1, end - data - 1);
    }

    internal static DvdButtons? Buttons(ReadOnlySpan<byte> sector)
    {
        if (Packet(sector) is not (>= 0 and var at) || sector[at + 3] != 0xBF || sector[at + 6] != 0) return null;
        var pci = at + 7;
        // Only a pack that brings new buttons is wanted.
        if (pci + 0x8E + 36 * 18 > sector.Length || (sector[pci + 0x61] & 3) == 0) return null;
        var groups = Math.Clamp(sector[pci + 0x6E] >> 4 & 3, 1, 3);
        var count = Math.Min(sector[pci + 0x71] & 0x3F, 36 / groups);
        if (count == 0) return null;

        var lit = new (int, int)[3];
        for (var i = 0; i < 3; i++)
        {
            var set = pci + 0x76 + i * 8;
            lit[i] = (BinaryPrimitives.ReadUInt16BigEndian(sector[set..]), BinaryPrimitives.ReadUInt16BigEndian(sector[(set + 2)..]));
        }

        var buttons = new DvdButton[count];
        for (var i = 0; i < count; i++)
        {
            var b = sector.Slice(pci + 0x8E + i * 18, 18);
            buttons[i] = new DvdButton(i + 1,
                (b[0] & 0x3F) << 4 | b[1] >> 4, (b[3] & 0x3F) << 4 | b[4] >> 4,
                (b[1] & 3) << 8 | b[2], (b[4] & 3) << 8 | b[5],
                b[6] & 0x3F, b[7] & 0x3F, b[8] & 0x3F, b[9] & 0x3F,
                b[3] >> 6 == 1, b[0] >> 6,
                BinaryPrimitives.ReadUInt64BigEndian(b[10..]));
        }
        return new DvdButtons(buttons, sector[pci + 0x74] & 0x3F, lit);
    }

    // The picture is kept packed line by line, every other line first, with a list of instructions
    // saying its colours, its place and where its lines are.
    internal static DvdPicture? Decode(byte[] unit)
    {
        int Word(int at) => unit[at] << 8 | unit[at + 1];
        var colours = 0x3210;
        var strengths = 0;
        int left = 0, top = 0, right = -1, bottom = -1, odd = 0, even = 0;

        var next = Word(2);
        for (var sequences = 0; sequences < 64; sequences++)
        {
            var start = next;
            next = Word(start + 2);
            for (var at = start + 4; at < unit.Length && unit[at] != 0xFF;)
            {
                switch (unit[at++])
                {
                    case 0x00 or 0x01 or 0x02: break;
                    case 0x03:
                        colours = Word(at);
                        at += 2;
                        break;
                    case 0x04:
                        strengths = Word(at);
                        at += 2;
                        break;
                    case 0x05:
                        left = unit[at] << 4 | unit[at + 1] >> 4;
                        right = (unit[at + 1] & 15) << 8 | unit[at + 2];
                        top = unit[at + 3] << 4 | unit[at + 4] >> 4;
                        bottom = (unit[at + 4] & 15) << 8 | unit[at + 5];
                        at += 6;
                        break;
                    case 0x06:
                        odd = Word(at);
                        even = Word(at + 2);
                        at += 4;
                        break;
                    case 0x07: at += Word(at); break;
                    default: at = unit.Length; break;
                }
            }
            if (next == start) break;
        }

        int width = right - left + 1, height = bottom - top + 1;
        if (width is < 1 or > 720 || height is < 1 or > 576 || odd == 0) return null;
        var pixels = new byte[width * height];
        for (var field = 0; field < 2; field++)
        {
            var nibble = (field == 0 ? odd : even) * 2;
            int Nibble()
            {
                if (nibble / 2 >= unit.Length) return 0;
                var value = nibble % 2 == 0 ? unit[nibble / 2] >> 4 : unit[nibble / 2] & 15;
                nibble++;
                return value;
            }
            for (var y = field; y < height; y += 2)
            {
                for (var x = 0; x < width;)
                {
                    // A run is one to four half bytes: a length and then one of four colours.
                    var code = Nibble();
                    if (code < 0x4) code = code << 4 | Nibble();
                    if (code < 0x10) code = code << 4 | Nibble();
                    if (code < 0x40) code = code << 4 | Nibble();
                    var run = code >> 2 is var given && given > 0 ? Math.Min(given, width - x) : width - x;
                    pixels.AsSpan(y * width + x, run).Fill((byte)(code & 3));
                    x += run;
                }
                nibble += nibble % 2;
            }
        }
        return new DvdPicture(left, top, width, height, pixels, colours, strengths);
    }

    /// <summary>
    /// The layer to lay over a video frame: the menu's picture, with the chosen button in its lit
    /// colours. Four bytes a place (blue, green, red, how solid).
    /// </summary>
    public static byte[] Draw(int width, int height, IReadOnlyList<int> palette, DvdPicture picture, DvdButtons? buttons, int chosen)
    {
        var layer = new byte[width * height * 4];
        var button = buttons?[chosen];
        var lit = button is { Colours: >= 1 and <= 3 } ? buttons!.Lit[button.Colours - 1] : default;
        for (var y = 0; y < picture.Height && picture.Top + y < height; y++)
        {
            for (var x = 0; x < picture.Width && picture.Left + x < width; x++)
            {
                int value = picture.Pixels[y * picture.Width + x], across = picture.Left + x, down = picture.Top + y;
                var on = button is { Colours: > 0 } && button.Holds(across, down);
                var strength = ((on ? lit.Strengths : picture.Strengths) >> (value * 4)) & 15;
                if (strength == 0) continue;
                var index = ((on ? lit.Colours : picture.Colours) >> (value * 4)) & 15;
                var colour = index < palette.Count ? palette[index] : 0;
                var at = (down * width + across) * 4;
                layer[at] = (byte)colour;
                layer[at + 1] = (byte)(colour >> 8);
                layer[at + 2] = (byte)(colour >> 16);
                layer[at + 3] = (byte)(strength * 17);
            }
        }
        return layer;
    }
}
