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
}
