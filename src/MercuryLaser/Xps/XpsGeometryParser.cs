using System.Globalization;
using MercuryLaser.Geometry;

namespace MercuryLaser.Xps;

/// <summary>
/// Parses XPS "abbreviated geometry" into straight segments. Handles M, L, H, V, C, Q, S, Z
/// in upper case (absolute) and lower case (relative), and the F0 / F1 fill rule prefix.
/// Arcs (A) are not supported.
/// </summary>
public static class XpsGeometryParser
{
    /// <summary>Page units per straight piece when flattening curves (about 0.13 mm).</summary>
    private const double CurveStep = 0.5;

    public static List<Subpath> Parse(string data, Affine toPage, out bool evenOdd)
    {
        evenOdd = true;
        List<Subpath> result = [];
        Subpath? current = null;
        double x = 0, y = 0, startX = 0, startY = 0, lastCtrlX = 0, lastCtrlY = 0;
        char command = ' ';
        bool lastWasCubic = false;
        int i = 0;

        void Emit(double px, double py)
        {
            Point2 p = toPage.Apply(px, py);
            current ??= Begin(startX, startY);
            if (current.Points.Count == 0 || current.Points[^1] != p) current.Points.Add(p);
        }
        Subpath Begin(double px, double py)
        {
            Subpath sub = new();
            sub.Points.Add(toPage.Apply(px, py));
            result.Add(sub);
            return sub;
        }
        void Curve(double x1, double y1, double x2, double y2, double x3, double y3)
        {
            double length = Dist(x, y, x1, y1) + Dist(x1, y1, x2, y2) + Dist(x2, y2, x3, y3);
            Point2 s = toPage.Apply(0, 0), u = toPage.Apply(1, 0);
            double scale = Math.Max(Dist(s.X, s.Y, u.X, u.Y), 1e-6);
            int steps = Math.Clamp((int)Math.Ceiling(length * scale / CurveStep), 2, 500);
            double x0 = x, y0 = y;
            for (int k = 1; k <= steps; k++)
            {
                double t = (double)k / steps, m = 1 - t;
                Emit(m * m * m * x0 + 3 * m * m * t * x1 + 3 * m * t * t * x2 + t * t * t * x3,
                     m * m * m * y0 + 3 * m * m * t * y1 + 3 * m * t * t * y2 + t * t * t * y3);
            }
            lastCtrlX = x2; lastCtrlY = y2; x = x3; y = y3;
        }

        while (true)
        {
            SkipSeparators(data, ref i);
            if (i >= data.Length) break;

            char c = data[i];
            if (char.IsLetter(c) && c != 'e' && c != 'E')
            {
                i++;
                if (c == 'F')
                {
                    SkipSeparators(data, ref i);
                    evenOdd = data[i++] == '0';
                    continue;
                }
                command = c;
                if (c is 'Z' or 'z')
                {
                    if (current is not null) current.Closed = true;
                    x = startX; y = startY; current = null;
                    lastWasCubic = false;
                }
                continue;
            }

            bool relative = char.IsLower(command);
            double bx = relative ? x : 0, by = relative ? y : 0;
            bool cubic = false;
            switch (char.ToUpperInvariant(command))
            {
                case 'M':
                    x = bx + Read(data, ref i); y = by + Read(data, ref i);
                    startX = x; startY = y;
                    current = Begin(x, y);
                    command = relative ? 'l' : 'L';         // further pairs are lines
                    break;
                case 'L':
                    x = bx + Read(data, ref i); y = by + Read(data, ref i);
                    Emit(x, y);
                    break;
                case 'H':
                    x = bx + Read(data, ref i);
                    Emit(x, y);
                    break;
                case 'V':
                    y = by + Read(data, ref i);
                    Emit(x, y);
                    break;
                case 'C':
                {
                    double x1 = bx + Read(data, ref i), y1 = by + Read(data, ref i);
                    double x2 = bx + Read(data, ref i), y2 = by + Read(data, ref i);
                    double x3 = bx + Read(data, ref i), y3 = by + Read(data, ref i);
                    Curve(x1, y1, x2, y2, x3, y3);
                    cubic = true;
                    break;
                }
                case 'S':
                {
                    double x1 = lastWasCubic ? 2 * x - lastCtrlX : x, y1 = lastWasCubic ? 2 * y - lastCtrlY : y;
                    double x2 = bx + Read(data, ref i), y2 = by + Read(data, ref i);
                    double x3 = bx + Read(data, ref i), y3 = by + Read(data, ref i);
                    Curve(x1, y1, x2, y2, x3, y3);
                    cubic = true;
                    break;
                }
                case 'Q':
                {
                    double qx = bx + Read(data, ref i), qy = by + Read(data, ref i);
                    double x3 = bx + Read(data, ref i), y3 = by + Read(data, ref i);
                    Curve(x + 2.0 / 3 * (qx - x), y + 2.0 / 3 * (qy - y),
                          x3 + 2.0 / 3 * (qx - x3), y3 + 2.0 / 3 * (qy - y3), x3, y3);
                    break;
                }
                case 'A':
                    throw new NotSupportedException("Arc segments are not supported yet.");
                default:
                    throw new InvalidDataException($"Unexpected \"{c}\" in a shape outline.");
            }
            lastWasCubic = cubic;
        }

        result.RemoveAll(s => s.Points.Count < 2);
        return result;
    }

    private static double Dist(double x1, double y1, double x2, double y2) =>
        Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));

    private static void SkipSeparators(string s, ref int i)
    {
        while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == ',')) i++;
    }

    private static double Read(string s, ref int i)
    {
        SkipSeparators(s, ref i);
        int start = i;
        if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
        while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
        if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
        {
            i++;
            if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
            while (i < s.Length && char.IsDigit(s[i])) i++;
        }
        if (i == start) throw new InvalidDataException("A shape outline is damaged (number expected).");
        return double.Parse(s.AsSpan(start, i - start), CultureInfo.InvariantCulture);
    }
}
