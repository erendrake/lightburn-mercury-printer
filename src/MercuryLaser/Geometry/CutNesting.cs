namespace MercuryLaser.Geometry;

/// <summary>
/// Which cut paths lie inside which closed outlines. Used to cut holes and inner
/// parts before the outline around them, so a piece does not move or drop out
/// before everything inside it is done.
/// </summary>
public static class CutNesting
{
    /// <summary>How close the ends must be, in pixels, for a path to count as a closed outline.</summary>
    private const double CloseEnough = 1.0;

    /// <summary>A path is closed when it ends where it started. Only closed paths can surround anything.</summary>
    public static bool IsClosed(IReadOnlyList<Point2> path)
    {
        if (path.Count < 4) return false;
        Point2 first = path[0], last = path[^1];
        return Math.Abs(first.X - last.X) <= CloseEnough && Math.Abs(first.Y - last.Y) <= CloseEnough;
    }

    /// <summary>
    /// True when <paramref name="inner"/> lies inside the closed <paramref name="outer"/>:
    /// its box fits inside the outline's box and is smaller, and more than half its points
    /// are inside the outline. Counting a majority lets a shape that touches the outline,
    /// such as a tab, still count as inside. Shapes that cross each other are inside neither.
    /// </summary>
    public static bool Surrounds(IReadOnlyList<Point2> outer, IReadOnlyList<Point2> inner)
    {
        if (ReferenceEquals(outer, inner) || inner.Count == 0 || !IsClosed(outer)) return false;
        BoundingBox o = BoundingBox.Of(outer), i = BoundingBox.Of(inner);
        bool fits = i.Left >= o.Left && i.Right <= o.Right && i.Top >= o.Top && i.Bottom <= o.Bottom;
        bool smaller = i.Left > o.Left || i.Right < o.Right || i.Top > o.Top || i.Bottom < o.Bottom;
        if (!fits || !smaller) return false;

        int insideCount = inner.Count(p => IsInside(outer, p));
        return insideCount * 2 > inner.Count;
    }

    /// <summary>For each path, how many closed outlines in the list surround it. 0 for the outermost.</summary>
    public static int[] Depths(IReadOnlyList<IReadOnlyList<Point2>> paths)
    {
        int[] depths = new int[paths.Count];
        for (int a = 0; a < paths.Count; a++)
        {
            if (!IsClosed(paths[a])) continue;
            for (int b = 0; b < paths.Count; b++)
            {
                if (a != b && Surrounds(paths[a], paths[b])) depths[b]++;
            }
        }
        return depths;
    }

    /// <summary>Even-odd test: a line from the point to the right crosses the outline an odd number of times.</summary>
    private static bool IsInside(IReadOnlyList<Point2> ring, Point2 point)
    {
        bool inside = false;
        for (int k = 0, j = ring.Count - 1; k < ring.Count; j = k++)
        {
            Point2 a = ring[k], b = ring[j];
            if ((a.Y > point.Y) == (b.Y > point.Y)) continue;
            double crossX = a.X + (point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
            if (point.X < crossX) inside = !inside;
        }
        return inside;
    }
}
