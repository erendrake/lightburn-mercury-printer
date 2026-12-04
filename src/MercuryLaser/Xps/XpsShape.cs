using MercuryLaser.Geometry;

namespace MercuryLaser.Xps;

/// <summary>One drawn shape, already flattened to straight segments, in page units (1/96 inch).</summary>
public sealed class XpsShape
{
    public List<Subpath> Subpaths { get; init; } = [];

    /// <summary>The shape's fill rule: true = even-odd, false = nonzero.</summary>
    public bool EvenOdd { get; init; }

    /// <summary>Null when the shape is not filled.</summary>
    public Rgb? Fill { get; init; }

    /// <summary>Null when the shape has no outline.</summary>
    public Rgb? Stroke { get; init; }
}
