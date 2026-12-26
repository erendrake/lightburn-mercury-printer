using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>The box round a piece of work on the table, in millimetres from the laser's home corner (back left).</summary>
/// <param name="LeftMm">Its left edge.</param>
/// <param name="TopMm">Its back edge.</param>
/// <param name="WidthMm">Its width.</param>
/// <param name="DepthMm">Its size from front to back.</param>
public sealed record WorkBox(double LeftMm, double TopMm, double WidthMm, double DepthMm)
{
    private const double EdgeRoomMm = 0.1;

    /// <summary>The right edge.</summary>
    public double RightMm => LeftMm + WidthMm;

    /// <summary>The front edge.</summary>
    public double BottomMm => TopMm + DepthMm;

    /// <summary>
    /// The box round everything a job does, or round the whole test when the job is one part of
    /// it (<see cref="LaserJob.WholeTest"/>). Null when the job has no picture to measure.
    /// </summary>
    public static WorkBox? Of(LaserJob job)
    {
        if (job.WholeTest is not null) return job.WholeTest;
        List<Point2> points = job.Picture?.Shapes.SelectMany(shape => shape.Outlines).SelectMany(outline => outline).ToList() ?? [];
        if (points.Count == 0) return null;
        double left = points.Min(p => p.X), top = points.Min(p => p.Y);
        return new WorkBox(left, top, points.Max(p => p.X) - left, points.Max(p => p.Y) - top);
    }

    /// <summary>
    /// A move cut short where it would take the box over the edge of the table. It stops a hair
    /// inside, so a place written down with two decimals still fits.
    /// </summary>
    public Point2 KeptOnTable(Point2 moveMm, double tableWidthMm, double tableDepthMm)
    {
        static double Kept(double move, double start, double size, double room) =>
            Math.Max(EdgeRoomMm - start, Math.Min(move, room - EdgeRoomMm - size - start));

        return new Point2(Kept(moveMm.X, LeftMm, WidthMm, tableWidthMm), Kept(moveMm.Y, TopMm, DepthMm, tableDepthMm));
    }
}
