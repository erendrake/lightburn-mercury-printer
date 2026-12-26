using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>A point of a LightBurn path, with its curve handles. Straight lines ignore them.</summary>
/// <param name="Position">Where the point is, in the shape's own coordinates.</param>
/// <param name="HandleOut">Control point for a curve leaving this point (c0 in the file).</param>
/// <param name="HandleIn">Control point for a curve arriving at this point (c1 in the file).</param>
internal readonly record struct LbrnVertex(Point2 Position, Point2 HandleOut, Point2 HandleIn);
