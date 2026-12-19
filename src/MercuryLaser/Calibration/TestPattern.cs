using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Calibration;

/// <summary>
/// The first thing to run on the laser: a grid that shows whether different pens really
/// get different power and speed.
///
/// Left block: engraved squares. Right block: outlined squares. In each block the columns
/// are power (low to high) and the rows are speed, one column per power and one row per
/// speed in the settings. Either block can be left out by giving it no powers and no
/// speeds. One cut around everything, last. Every square is a pen of its own, and the
/// laser holds 16 pens in a job, so that is the most squares (15 with the cut around).
///
/// The job itself comes from <see cref="JobBuilder"/>, like every drawing's, so the limits,
/// the bed size from the Settings page and the picture are the same for both.
/// </summary>
public static class TestPattern
{
    /// <summary>Builds the job. The report is the legend: which pen is which square.</summary>
    public static LaserJob Build(LaserSettings settings)
    {
        Validate(settings);

        double step = settings.CellMm + settings.GapMm;
        int fillColumns = settings.Fill.Powers.Length;
        List<PenWork> pens = [];
        StringBuilder legend = new();

        // Every square is the same whole number of pixels, wherever it sits.
        int Px(double mm) => (int)Math.Round(Length.Pixels(mm, settings.Dpi));
        List<Point2> Square(int column, int row) => Box(
            Px(settings.OriginXmm + settings.MarginMm + column * step), Px(settings.OriginYmm + settings.MarginMm + row * step),
            Px(settings.CellMm), Px(settings.CellMm));

        legend.AppendLine("Pen  Kind     Power  Speed  Position (column, row from top-left)");
        for (int row = 0; row < settings.Fill.Speeds.Length; row++)
        {
            for (int col = 0; col < fillColumns; col++)
            {
                PenWork pen = new() { Name = $"Fill {pens.Count + 1}", Detail = "Fill", Power = settings.Fill.Powers[col], Speed = settings.Fill.Speeds[row] };
                pen.Fills.Add(new FillRegion([Square(col, row)], EvenOdd: false));
                pens.Add(pen);
                legend.AppendLine($"{pens.Count,3}  fill     {pen.Power,5}  {pen.Speed,5}  column {col + 1}, row {row + 1}");
            }
        }
        for (int row = 0; row < settings.Outline.Speeds.Length; row++)
        {
            for (int col = 0; col < settings.Outline.Powers.Length; col++)
            {
                PenWork pen = new() { Name = $"Line {pens.Count + 1}", Detail = "Line", Power = settings.Outline.Powers[col], Speed = settings.Outline.Speeds[row] };
                pen.Cuts.Add(Square(fillColumns + col, row));
                pens.Add(pen);
                legend.AppendLine($"{pens.Count,3}  outline  {pen.Power,5}  {pen.Speed,5}  column {col + fillColumns + 1}, row {row + 1}");
            }
        }

        (double widthMm, double heightMm) = Size(settings);
        if (settings.Cutout.Enabled)
        {
            PenWork pen = new() { Name = "Cutout", Detail = "Line", Power = settings.Cutout.Power, Speed = settings.Cutout.Speed };
            pen.Cuts.Add(Box(Px(settings.OriginXmm), Px(settings.OriginYmm), Px(widthMm), Px(heightMm)));
            pens.Add(pen);
            legend.AppendLine($"{pens.Count,3}  cutout   {pen.Power,5}  {pen.Speed,5}  outer rectangle, cut last");
        }

        legend.AppendLine();
        legend.AppendLine($"Pattern: {widthMm:0.#} x {heightMm:0.#} mm, top-left corner at {settings.OriginXmm:0.#}, {settings.OriginYmm:0.#} mm from home. {settings.Dpi} DPI.");
        return JobBuilder.Build(settings, "MercuryTest", pens, notes: [], allowMove: false) with { Report = legend.ToString() };
    }

    /// <summary>The overall size of the pattern, in millimetres.</summary>
    public static (double WidthMm, double HeightMm) Size(LaserSettings settings)
    {
        int columns = settings.Fill.Powers.Length + settings.Outline.Powers.Length;
        int rows = Math.Max(settings.Fill.Speeds.Length, settings.Outline.Speeds.Length);
        return (2 * settings.MarginMm + columns * settings.CellMm + Math.Max(columns - 1, 0) * settings.GapMm,
                2 * settings.MarginMm + rows * settings.CellMm + Math.Max(rows - 1, 0) * settings.GapMm);
    }

    /// <summary>How many pens the pattern needs: one per square, and one for the cut around it.</summary>
    public static int PenCount(LaserSettings settings) =>
        settings.Fill.Powers.Length * settings.Fill.Speeds.Length
        + settings.Outline.Powers.Length * settings.Outline.Speeds.Length
        + (settings.Cutout.Enabled ? 1 : 0);

    private static List<Point2> Box(int left, int top, int width, int height) =>
        [new(left, top), new(left + width, top), new(left + width, top + height), new(left, top + height), new(left, top)];

    private static void Validate(LaserSettings settings)
    {
        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        // A block with powers but no speeds (or the other way round) has no squares, which is never what was meant.
        Require((settings.Fill.Powers.Length == 0) == (settings.Fill.Speeds.Length == 0),
                "fill needs both powers and speeds, or neither to leave the filled squares out.");
        Require((settings.Outline.Powers.Length == 0) == (settings.Outline.Speeds.Length == 0),
                "outline needs both powers and speeds, or neither to leave the outlined squares out.");
        Require(settings.Fill.Powers.Length + settings.Outline.Powers.Length > 0,
                "The pattern has no squares. Give fill or outline some powers and speeds.");
        int penCount = PenCount(settings);
        Require(penCount <= MercuryMachine.Pens,
                $"The pattern needs {penCount} different settings (one per square, and one for the cut around it). " +
                $"The laser can hold {MercuryMachine.Pens} in one job. Use fewer powers or speeds.");

        Require(settings.CellMm > 0 && settings.GapMm >= 0 && settings.MarginMm >= 0, "Sizes must be positive.");

        // The pattern's own words for not fitting; JobBuilder's are about a LightBurn drawing.
        (double widthMm, double heightMm) = Size(settings);
        BedInUse bed = JobBuilder.Bed(settings);
        Require(settings.OriginXmm >= 0 && settings.OriginYmm >= 0, "The origin must not be negative.");
        Require(settings.OriginXmm + widthMm <= bed.WidthMm && settings.OriginYmm + heightMm <= bed.DepthMm,
                $"The pattern ({widthMm:0.#} x {heightMm:0.#} mm) does not fit on the {bed.WidthMm:0.#} x {bed.DepthMm:0.#} mm bed from that origin.");
    }
}
