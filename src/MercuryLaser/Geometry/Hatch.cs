namespace MercuryLaser.Geometry;

/// <summary>Fills a shape with parallel lines, for fills the laser cannot sweep itself.</summary>
public static class Hatch
{
    private const double Epsilon = 1e-9;

    /// <summary>
    /// Parallel lines at an angle, <paramref name="spacing"/> apart, clipped to a convex polygon.
    /// Every second line is reversed, so the head zigzags instead of returning each time.
    /// </summary>
    /// <param name="square">The closed outline (first point equals last), in any units. It must be convex.</param>
    /// <param name="angleDegrees">0 is along X, 90 is along Y. Angles run from X towards +Y, so on a page with Y down they run clockwise.</param>
    /// <param name="spacing">The distance between lines, in the same units as the outline.</param>
    /// <returns>One two-point line for each stripe, first to last.</returns>
    public static List<List<Point2>> Lines(IReadOnlyList<Point2> square, double angleDegrees, double spacing)
    {
        if (!(spacing > 0)) throw new ArgumentOutOfRangeException(nameof(spacing), "The spacing must be more than zero.");

        if (square.Count < 4 || square[0] != square[^1]) throw new ArgumentException("The outline must be closed: the last point must equal the first.", nameof(square));

        double radians = angleDegrees * Math.PI / 180;
        double cos = Math.Cos(radians), sin = Math.Sin(radians);
        // Turn the shape so the lines become horizontal, clip row by row, then turn the lines back.
        List<Point2> turned = square.Select(p => new Point2(p.X * cos + p.Y * sin, -p.X * sin + p.Y * cos)).ToList();
        double top = turned.Min(p => p.Y), bottom = turned.Max(p => p.Y);

        List<List<Point2>> lines = [];
        int count = (int)Math.Floor((bottom - top) / spacing + Epsilon);
        for (int i = 0; i <= count; i++)
        {
            double y = top + i * spacing;
            double min = double.MaxValue, max = double.MinValue;
            for (int e = 0; e + 1 < turned.Count; e++)
            {
                Point2 a = turned[e], b = turned[e + 1];
                if (Math.Abs(a.Y - b.Y) < Epsilon)
                {
                    if (Math.Abs(a.Y - y) >= Epsilon) continue;
                    min = Math.Min(min, Math.Min(a.X, b.X));
                    max = Math.Max(max, Math.Max(a.X, b.X));
                }
                else if (y >= Math.Min(a.Y, b.Y) - Epsilon && y <= Math.Max(a.Y, b.Y) + Epsilon)
                {
                    double x = a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X);
                    min = Math.Min(min, x);
                    max = Math.Max(max, x);
                }
            }

            if (max - min <= Epsilon) continue;
            Point2 start = new(min * cos - y * sin, min * sin + y * cos);
            Point2 end = new(max * cos - y * sin, max * sin + y * cos);
            lines.Add(lines.Count % 2 == 0 ? [start, end] : [end, start]);
        }

        return lines;
    }
}
