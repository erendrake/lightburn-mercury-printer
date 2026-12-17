using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Small helpers the experiments share for drawing squares in page pixels.</summary>
internal static class ExperimentShapes
{
    /// <summary>A closed rectangle, from millimetres on the table to page pixels.</summary>
    public static List<Point2> Rectangle(LaserSettings settings, double leftMm, double topMm, double widthMm, double heightMm)
    {
        double left = ExperimentLayout.Px(settings, leftMm), top = ExperimentLayout.Px(settings, topMm);
        double right = ExperimentLayout.Px(settings, leftMm + widthMm), bottom = ExperimentLayout.Px(settings, topMm + heightMm);
        return [new Point2(left, top), new Point2(right, top), new Point2(right, bottom), new Point2(left, bottom), new Point2(left, top)];
    }

    /// <summary>A pen that fills one rectangle.</summary>
    public static PenWork FillSquare(LaserSettings settings, string name, double power, double speed,
                                     double leftMm, double topMm, double sizeMm)
    {
        PenWork pen = new() { Name = name, Detail = "Fill", Power = power, Speed = speed };
        pen.Fills.Add(new FillRegion([Rectangle(settings, leftMm, topMm, sizeMm, sizeMm)], EvenOdd: false));
        return pen;
    }

    /// <summary>A pen that follows the outline of one rectangle.</summary>
    public static PenWork OutlineBox(LaserSettings settings, string name, double power, double speed,
                                     double leftMm, double topMm, double widthMm, double heightMm)
    {
        PenWork pen = new() { Name = name, Detail = "Line", Power = power, Speed = speed };
        pen.Cuts.Add(Rectangle(settings, leftMm, topMm, widthMm, heightMm));
        return pen;
    }
}
