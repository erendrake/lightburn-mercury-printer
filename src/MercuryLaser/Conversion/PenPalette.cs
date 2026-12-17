using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>
/// Colors for pens that have none of their own, such as an experiment's, so a picture of the
/// job still tells the pens apart. Each is dark enough to see on the white picture.
/// </summary>
public static class PenPalette
{
    private static readonly Rgb[] Colors =
    [
        new(0, 0, 0),           // black
        new(220, 38, 38),       // red
        new(37, 99, 235),       // blue
        new(22, 163, 74),       // green
        new(234, 88, 12),       // orange
        new(147, 51, 234),      // purple
        new(13, 148, 136),      // teal
        new(219, 39, 119),      // pink
        new(120, 53, 15),       // brown
        new(101, 163, 13),      // lime
        new(30, 58, 138),       // navy
        new(190, 18, 60),       // crimson
        new(8, 145, 178),       // cyan
        new(161, 98, 7),        // ochre
        new(71, 85, 105),       // slate
        new(126, 34, 206),      // violet
    ];

    /// <summary>The color for a pen, from 1. Past the sixteenth the colors repeat.</summary>
    public static Rgb For(int pen) => Colors[((pen - 1) % Colors.Length + Colors.Length) % Colors.Length];

    /// <summary>
    /// The same picture, with every shape that has no color given its pen's color. Null stays
    /// null: some jobs are written without a picture, and the window then shows the empty table.
    /// </summary>
    public static JobPicture? FillIn(JobPicture? picture) => picture is null ? null : picture with
    {
        Shapes = picture.Shapes.Select(shape => shape.Color is null ? shape with { Color = For(shape.Pen) } : shape).ToList(),
    };
}
