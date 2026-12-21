using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments;

/// <summary>
/// The one small font for labels burned beside a test, five dots wide and seven high. It is
/// built in so a job is the same on every PC. It has only the characters the labels need.
/// </summary>
public static class BlockFont
{
    /// <summary>Dots from the top of a character to its bottom.</summary>
    public const int HeightDots = 7;

    private const int WidthDots = 5;

    /// <summary>Each character is its seven rows, five bits each, the leftmost dot highest.</summary>
    private static readonly Dictionary<char, byte[]> Glyphs = new()
    {
        ['0'] = [0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E],
        ['1'] = [0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E],
        ['2'] = [0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F],
        ['3'] = [0x1F, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0E],
        ['4'] = [0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02],
        ['5'] = [0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E],
        ['6'] = [0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E],
        ['7'] = [0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08],
        ['8'] = [0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E],
        ['9'] = [0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C],
        ['.'] = [0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C],
        ['%'] = [0x18, 0x19, 0x02, 0x04, 0x08, 0x13, 0x03],
        ['D'] = [0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C],
        ['E'] = [0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F],
        ['O'] = [0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E],
        ['P'] = [0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10],
        ['R'] = [0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11],
        ['S'] = [0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E],
        ['W'] = [0x11, 0x11, 0x11, 0x15, 0x15, 0x15, 0x0A],
        [' '] = [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00],
    };

    /// <summary>How many dots wide a text is, with one blank dot between characters.</summary>
    public static int TextWidthDots(string text) => text.Length == 0 ? 0 : text.Length * (WidthDots + 1) - 1;

    /// <summary>
    /// The text's burned dots, as column and row from its top-left corner. Throws for a
    /// character the font does not have.
    /// </summary>
    public static IReadOnlyList<PixelPoint> Dots(string text)
    {
        List<PixelPoint> dots = new();
        for (int i = 0; i < text.Length; i++)
        {
            if (!Glyphs.TryGetValue(text[i], out byte[]? rows))
                throw new ArgumentException($"The label font has no \"{text[i]}\".", nameof(text));
            for (int row = 0; row < HeightDots; row++)
            {
                for (int column = 0; column < WidthDots; column++)
                {
                    if ((rows[row] >> (WidthDots - 1 - column) & 1) == 1) dots.Add(new PixelPoint(i * (WidthDots + 1) + column, row));
                }
            }
        }

        return dots;
    }

    /// <summary>
    /// The same text as strokes between the middles of neighbouring dots, for labels drawn as
    /// line work. Each stroke is as long as it can be. Dots joined round a corner get no
    /// diagonal as well.
    /// </summary>
    public static IReadOnlyList<(PixelPoint From, PixelPoint To)> Strokes(string text)
    {
        HashSet<PixelPoint> dots = [.. Dots(text)];
        bool Joined(PixelPoint a, int dx, int dy) =>
            dots.Contains(a) && dots.Contains(new PixelPoint(a.X + dx, a.Y + dy)) &&
            (dx == 0 || dy == 0 || (!dots.Contains(new PixelPoint(a.X + dx, a.Y)) && !dots.Contains(new PixelPoint(a.X, a.Y + dy))));

        List<(PixelPoint From, PixelPoint To)> strokes = [];
        foreach (PixelPoint dot in dots.OrderBy(d => d.X / (WidthDots + 1)).ThenBy(d => d.Y).ThenBy(d => d.X))
        {
            foreach ((int dx, int dy) in new[] { (1, 0), (0, 1), (1, 1), (-1, 1) })
            {
                if (Joined(new PixelPoint(dot.X - dx, dot.Y - dy), dx, dy)) continue;     // the middle of a stroke already drawn
                PixelPoint end = dot;
                while (Joined(end, dx, dy)) end = new PixelPoint(end.X + dx, end.Y + dy);
                if (end != dot) strokes.Add((dot, end));
            }
        }

        return strokes;
    }
}
