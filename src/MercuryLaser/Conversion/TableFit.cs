using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>
/// How a table measured in millimetres is fitted into a rectangle of screen pixels:
/// as large as it will go without stretching, centered, with a margin all round.
/// </summary>
/// <param name="Scale">Screen pixels per millimetre.</param>
/// <param name="Left">Where the table's left edge lands.</param>
/// <param name="Top">Where the table's back edge lands.</param>
public readonly record struct TableFit(double Scale, double Left, double Top)
{
    public static TableFit Inside(double viewWidth, double viewHeight, double tableWidthMm, double tableHeightMm, double margin)
    {
        double roomAcross = Math.Max(1, viewWidth - 2 * margin);
        double roomDown = Math.Max(1, viewHeight - 2 * margin);
        double scale = Math.Min(roomAcross / tableWidthMm, roomDown / tableHeightMm);
        return new TableFit(scale, (viewWidth - tableWidthMm * scale) / 2, (viewHeight - tableHeightMm * scale) / 2);
    }

    /// <summary>A point on the table, as a point on the screen.</summary>
    public Point2 ToView(Point2 mm) => new(Left + mm.X * Scale, Top + mm.Y * Scale);
}
