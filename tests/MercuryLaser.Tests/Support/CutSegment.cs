using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Support;

/// <summary>One straight cut, in machine pixels.</summary>
internal sealed record CutSegment(PixelPoint From, PixelPoint To, int Pen);
