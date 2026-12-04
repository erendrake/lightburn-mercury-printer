using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>One pen's engraved area, or one pen's cut lines, in a <see cref="JobPicture"/>.</summary>
/// <param name="Pen">The pen number, from 1.</param>
/// <param name="Color">The LightBurn layer's or pen's color. Null if unknown.</param>
/// <param name="Filled">True for an engraved area (the outlines are filled in). False for cut lines.</param>
/// <param name="EvenOdd">For a filled shape: an outline inside another makes a hole.</param>
/// <param name="Outlines">The outlines or lines, each a run of points in millimetres from the home corner.</param>
public sealed record PictureShape(int Pen, Rgb? Color, bool Filled, bool EvenOdd, IReadOnlyList<IReadOnlyList<Point2>> Outlines);
