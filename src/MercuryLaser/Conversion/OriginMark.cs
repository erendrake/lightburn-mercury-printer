using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>
/// Where the drawing program's 0, 0 sits on the laser's table, and which way its numbers
/// grow from there. For a picture that shows the person which corner their drawing is
/// measured from.
/// </summary>
/// <param name="PositionMm">The origin in millimetres from the laser's home corner (back left).</param>
/// <param name="Corner">The corner in plain words, the way LightBurn names it: "front left".</param>
/// <param name="XToTheRight">True when x grows to the right, false when it grows to the left.</param>
/// <param name="YTowardTheBack">True when y grows toward the back of the laser, false when toward the front.</param>
public sealed record OriginMark(Point2 PositionMm, string Corner, bool XToTheRight, bool YTowardTheBack);
