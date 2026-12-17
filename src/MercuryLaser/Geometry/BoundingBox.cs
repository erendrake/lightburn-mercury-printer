namespace MercuryLaser.Geometry;

/// <summary>The smallest upright box around some points.</summary>
internal readonly record struct BoundingBox(double Left, double Top, double Right, double Bottom)
{
    public static BoundingBox Of(IReadOnlyList<Point2> points) =>
        new(points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
}
