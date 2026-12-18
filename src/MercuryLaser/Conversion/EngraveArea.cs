using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>A picture to engrave with one pen, placed on the page.</summary>
/// <param name="Pen">The pen number, 1 based.</param>
/// <param name="Left">Page x of the picture's left edge, in pixels.</param>
/// <param name="Top">Page y of the picture's top (back) edge, in pixels.</param>
/// <param name="Bitmap">Where it burns.</param>
/// <param name="Levels">In a 3D mode job, how deep each pixel burns. The same size as <paramref name="Bitmap"/>.</param>
internal sealed record EngraveArea(int Pen, int Left, int Top, MonoBitmap Bitmap, GrayBitmap? Levels = null);
