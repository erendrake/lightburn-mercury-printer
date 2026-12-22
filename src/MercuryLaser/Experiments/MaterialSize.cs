using System.Globalization;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments;

/// <summary>
/// How big a piece of material a step needs, in words for dad. It is worked out from the job
/// itself, so it stays right when Chris changes a number or the stamp text changes. The piece
/// is measured from the front left corner of the table, because that is where it is laid and
/// the work starts a little way in from there: a piece the size of the drawing is too small.
/// </summary>
public static class MaterialSize
{
    /// <summary>Material left over past the work, at the right and at the back: room to hold it down and to pencil a number on it.</summary>
    public const double SpareMm = 25;

    /// <summary>
    /// The size sentence for a step's job. Null when the step's own words give the size
    /// (<see cref="ExperimentStep.MaterialGivesSize"/>) or the job has no picture to measure.
    /// </summary>
    public static string? For(ExperimentStep step, LaserJob job)
    {
        if (step.MaterialGivesSize || job.Picture is not JobPicture picture) return null;
        if (job.TestBackRightMm is Point2 corner)
            return Sentence(corner.X, picture.TableHeightMm - corner.Y, picture.TableWidthMm, picture.TableHeightMm);
        List<Point2> points = picture.Shapes.SelectMany(shape => shape.Outlines).SelectMany(outline => outline).ToList();
        if (points.Count == 0) return null;
        return Sentence(points.Max(p => p.X), picture.TableHeightMm - points.Min(p => p.Y), picture.TableWidthMm, picture.TableHeightMm);
    }

    /// <summary>The sentence for work that reaches this far from the front left corner, on a table this big.</summary>
    /// <param name="rightMm">How far the work reaches from the left edge.</param>
    /// <param name="backMm">How far the work reaches from the front edge.</param>
    /// <param name="tableWidthMm">Width of the bed in use.</param>
    /// <param name="tableDepthMm">Depth of the bed in use.</param>
    public static string Sentence(double rightMm, double backMm, double tableWidthMm, double tableDepthMm)
    {
        string width = Side(rightMm, tableWidthMm, "wide");
        string depth = Side(backMm, tableDepthMm, "deep");
        return $"It must be at least {width} and {depth}, measured from the front left corner of the table.";
    }

    /// <summary>One side in whole inches, rounded up, or the table's own size when a piece that long would hang over it.</summary>
    private static string Side(double reachMm, double tableMm, string word)
    {
        // The little taken off keeps 254.0000001 mm from becoming 11 inches.
        int inches = (int)Math.Ceiling((reachMm + SpareMm) / Length.MillimetresPerInch - 0.001);
        if (inches * Length.MillimetresPerInch > tableMm)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{tableMm / Length.MillimetresPerInch:0.#} inches ({tableMm:0} mm) {word} (as {word} as the table)");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{inches} inches ({inches * Length.MillimetresPerInch:0} mm) {word}");
    }
}
