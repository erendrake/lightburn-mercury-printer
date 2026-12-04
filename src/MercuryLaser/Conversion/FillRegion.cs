using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>An area to engrave: one or more closed outlines filled together.</summary>
/// <param name="Rings">The outlines, in page pixels.</param>
/// <param name="EvenOdd">True: an outline inside another makes a hole. False: the "nonzero" rule.</param>
public sealed record FillRegion(List<List<Point2>> Rings, bool EvenOdd);
