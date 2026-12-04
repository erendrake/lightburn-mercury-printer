namespace MercuryLaser.Geometry;

/// <summary>One continuous outline, already flattened to straight segments.</summary>
public sealed class Subpath
{
    public List<Point2> Points { get; } = [];

    /// <summary>True when the outline returns to where it started.</summary>
    public bool Closed { get; set; }
}
