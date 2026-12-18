using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>One cut path, placed on the page, with the pen that cuts it.</summary>
/// <param name="Pen">The pen number, 1 based.</param>
/// <param name="Depth">How many closed outlines surround the path.</param>
internal sealed record CutItem(int Pen, List<Point2> Path, int Depth);
