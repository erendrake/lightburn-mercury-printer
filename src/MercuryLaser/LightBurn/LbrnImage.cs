using MercuryLaser.Geometry;
using MercuryLaser.Imaging;

namespace MercuryLaser.LightBurn;

/// <summary>
/// One picture from a LightBurn file (a Bitmap shape), as stored: its pixels, its size,
/// where it sits, and the Adjust Image settings that belong to it.
/// </summary>
/// <param name="Pixels">The picture as gray, decoded from the PNG LightBurn keeps in the file. Not yet adjusted.</param>
/// <param name="WidthMm">The W attribute: width before the transform.</param>
/// <param name="HeightMm">The H attribute: height before the transform.</param>
/// <param name="Transform">The shape's XForm combined with those of the groups it sits in.</param>
public sealed record LbrnImage(GrayImage Pixels, double WidthMm, double HeightMm, Affine Transform, ImageAdjustments Adjustments)
{
    /// <summary>
    /// From picture coordinates (0, 0 at the top-left corner of the first stored pixel, one
    /// unit per pixel) to LightBurn's workspace, in millimetres.
    ///
    /// The picture is centred on its own origin, like LightBurn's rectangles and ellipses
    /// (inferred: no file has shown it either way yet). The first stored row is at the low-Y
    /// edge: in DEgg.lbrn2 the stored PNG is upside down compared with LightBurn's own
    /// thumbnail of the same file, and LightBurn's Y grows away from the origin corner.
    /// </summary>
    public Affine PixelsToWorkspace =>
        Affine.ScaleThenMove(WidthMm / Pixels.Width, HeightMm / Pixels.Height, -WidthMm / 2, -HeightMm / 2).Then(Transform);
}
