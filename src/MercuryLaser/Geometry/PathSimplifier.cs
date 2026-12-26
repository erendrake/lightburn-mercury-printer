namespace MercuryLaser.Geometry;

/// <summary>Removes points from a cut path that do not change its shape.</summary>
public static class PathSimplifier
{
    /// <summary>
    /// Drops repeated points and merges runs of segments that continue in exactly the
    /// same direction. Flattened curves and rounded-to-pixel paths are full of these,
    /// and each one would otherwise be a separate tiny move for the laser.
    /// </summary>
    public static List<PixelPoint> Simplify(IEnumerable<PixelPoint> points)
    {
        List<PixelPoint> result = [];
        foreach (PixelPoint p in points)
        {
            if (result.Count > 0 && result[^1] == p) continue;
            if (result.Count >= 2)
            {
                PixelPoint a = result[^2];
                PixelPoint b = result[^1];
                long cross = (long)(b.X - a.X) * (p.Y - b.Y) - (long)(b.Y - a.Y) * (p.X - b.X);
                long dot = (long)(b.X - a.X) * (p.X - b.X) + (long)(b.Y - a.Y) * (p.Y - b.Y);
                if (cross == 0 && dot > 0)
                {
                    result[^1] = p;                           // same line, same direction: extend it
                    continue;
                }
            }
            result.Add(p);
        }
        return result;
    }

    /// <summary>
    /// The same path with fewer, longer pieces: drops every point that is within
    /// <paramref name="tolerance"/> of the line that replaces it (Douglas-Peucker). The laser slows
    /// down for short pieces, so a curve made of many burns darker than a straight line. The ends
    /// stay, and so does the point farthest from the start of a closed path. Use it before rounding to
    /// pixels: rounding a finely chopped curve makes zigzags that this could not tell from its shape.
    /// </summary>
    /// <param name="tolerance">In the same unit as the points.</param>
    public static List<Point2> Straighten(IReadOnlyList<Point2> points, double tolerance)
    {
        if (points.Count < 3) return [.. points];

        bool[] keep = new bool[points.Count];
        keep[0] = keep[^1] = true;
        Stack<(int First, int Last)> spans = [];
        spans.Push((0, points.Count - 1));
        bool closed = points[0] == points[^1];
        while (spans.TryPop(out (int First, int Last) span))
        {
            int farthest = -1;
            double most = closed && span == (0, points.Count - 1) ? 0 : tolerance;      // a loop never folds up into nothing
            for (int i = span.First + 1; i < span.Last; i++)
            {
                double distance = FromSegment(points[i], points[span.First], points[span.Last]);
                if (distance <= most) continue;
                most = distance;
                farthest = i;
            }
            if (farthest < 0) continue;
            keep[farthest] = true;
            spans.Push((span.First, farthest));
            spans.Push((farthest, span.Last));
        }
        return [.. points.Where((_, i) => keep[i])];
    }

    /// <summary>How far a point is from a piece of line, its ends included. So a path that doubles back keeps its turning point.</summary>
    private static double FromSegment(Point2 p, Point2 a, Point2 b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, square = dx * dx + dy * dy;
        double along = square == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / square, 0, 1);
        double x = p.X - a.X - along * dx, y = p.Y - a.Y - along * dy;
        return Math.Sqrt(x * x + y * y);
    }
}
