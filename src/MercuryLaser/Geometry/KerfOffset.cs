using Clipper2Lib;

namespace MercuryLaser.Geometry;

/// <summary>
/// Moves cut lines sideways to make up for the width the laser burns away, so the
/// piece that is left has the drawn size. The polygon math is Clipper2's (decisions D67).
/// </summary>
public static class KerfOffset
{
    /// <summary>Decimal places Clipper2 keeps: a hundred-thousandth of a millimetre.</summary>
    private const int Precision = 5;

    /// <summary>How far a sharp corner may reach, in multiples of the offset, before it is cut off square.</summary>
    private const double MiterLimit = 4;

    /// <summary>How far two areas may differ, as a part of the outline's own, and still count as the same.</summary>
    private const double AreaTolerance = 0.001;

    /// <summary>
    /// Moves every closed outline by <paramref name="offsetMm"/>: outward when positive, inward
    /// when negative. An outline inside another moves the other way, because it is a hole,
    /// and one inside that is a part again. Each outline is moved by itself, so parts
    /// that end up touching stay separate cuts.
    /// </summary>
    public static KerfResult Apply(IReadOnlyList<Subpath> paths, double offsetMm)
    {
        List<Subpath> result = [];
        int open = 0, crossing = 0, vanished = 0;
        int[] depths = CutNesting.Depths(paths.Select(p => (IReadOnlyList<Point2>)(p.Closed ? p.Points : [])).ToList());

        for (int i = 0; i < paths.Count; i++)
        {
            if (!paths[i].Closed)
            {
                open++;
                result.Add(paths[i]);
                continue;
            }

            PathD drawn = new(paths[i].Points.Select(p => new PointD(p.X, p.Y)));
            // The outside edge, with its rings turned the way InflatePaths needs, whichever way it was drawn.
            PathsD edge = Clipper.BooleanOp(ClipType.Union, [drawn], null, FillRule.NonZero, Precision);
            double drawnArea = Math.Abs(Clipper.Area(drawn));
            if (Math.Abs(Clipper.Area(edge) - drawnArea) > AreaTolerance * Math.Max(drawnArea, Clipper.Area(edge))) crossing++;

            double outward = depths[i] % 2 == 0 ? offsetMm : -offsetMm;
            PathsD moved = Clipper.InflatePaths(edge, outward, JoinType.Miter, EndType.Polygon, MiterLimit, Precision);
            if (moved.Count == 0) vanished++;
            foreach (PathD ring in moved) result.Add(ToSubpath(ring));
        }
        return new KerfResult(result, open, crossing, vanished);
    }

    /// <summary>Clipper2 leaves out the last point of a ring; ours end where they start.</summary>
    private static Subpath ToSubpath(PathD ring)
    {
        Subpath outline = new() { Closed = true };
        foreach (PointD p in ring) outline.Points.Add(new Point2(p.x, p.y));
        outline.Points.Add(outline.Points[0]);
        return outline;
    }
}
