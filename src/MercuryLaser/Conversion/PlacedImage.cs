using MercuryLaser.Geometry;
using MercuryLaser.Imaging;

namespace MercuryLaser.Conversion;

/// <summary>A picture to engrave, as dots or as depth, already adjusted and placed on the page.</summary>
/// <param name="Pixels">The picture as gray. 0 (black) burns, 255 (white) does not.</param>
/// <param name="ImageToPage">
/// From picture coordinates (0, 0 at the top-left corner of the first stored pixel, one
/// unit per pixel) to page pixels.
/// </param>
/// <param name="Dither">How the shades of gray become dots. Null engraves them as depth: darker burns deeper.</param>
public sealed record PlacedImage(GrayImage Pixels, Affine ImageToPage, DitherMethod? Dither)
{
    /// <summary>For depth: the burn level of white, from LightBurn's Min Power. 0 leaves white alone.</summary>
    public byte WhiteLevel { get; init; }

    /// <summary>True when the picture needs the laser's 3D mode.</summary>
    public bool IsDepth => Dither is null;

    /// <summary>The picture's four corners in page pixels.</summary>
    public List<Point2> Corners =>
    [
        ImageToPage.Apply(0, 0), ImageToPage.Apply(Pixels.Width, 0),
        ImageToPage.Apply(Pixels.Width, Pixels.Height), ImageToPage.Apply(0, Pixels.Height),
    ];

    /// <summary>The same picture moved by <paramref name="shift"/> page pixels.</summary>
    public PlacedImage MovedBy(Point2 shift) =>
        this with { ImageToPage = ImageToPage.Then(Affine.ScaleThenMove(1, 1, shift.X, shift.Y)) };
}
