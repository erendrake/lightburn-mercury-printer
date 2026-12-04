namespace MercuryLaser.Geometry;

/// <summary>
/// A point with fractional coordinates. The unit depends on where it is used:
/// millimetres in a LightBurn project, 1/96 inch in an XPS page, pixels in a job.
/// </summary>
public readonly record struct Point2(double X, double Y)
{
    public static implicit operator Point2((double X, double Y) pair) => new(pair.X, pair.Y);
}
