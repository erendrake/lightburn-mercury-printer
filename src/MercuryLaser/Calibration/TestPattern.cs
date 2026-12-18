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
/// </summary>
public static class TestPattern
{
    /// <summary>Builds the job. The report is the legend: which pen is which square.</summary>
    public static LaserJob Build(LaserSettings settings)
    {
        Validate(settings);

        int Px(double mm) => (int)Math.Round(mm * settings.Dpi / 25.4);
        double step = settings.CellMm + settings.GapMm;
        int cell = Px(settings.CellMm);
        int fillColumns = settings.Fill.Powers.Length;

        List<PenSetting> pens = [];
        StringBuilder legend = new();
        List<(int Pen, double Xmm, double Ymm)> fills = [];
        List<(int Pen, double Xmm, double Ymm)> outlines = [];

        legend.AppendLine("Pen  Kind     Power  Speed  Position (column, row from top-left)");
        for (int row = 0; row < settings.Fill.Speeds.Length; row++)
        {
            for (int col = 0; col < fillColumns; col++)
            {
                pens.Add(PenSetting.FromPercent(settings.Fill.Speeds[row], settings.Fill.Powers[col]));
                fills.Add((pens.Count, settings.MarginMm + col * step, settings.MarginMm + row * step));
                legend.AppendLine($"{pens.Count,3}  fill     {settings.Fill.Powers[col],5}  {settings.Fill.Speeds[row],5}  column {col + 1}, row {row + 1}");
            }
        }
        for (int row = 0; row < settings.Outline.Speeds.Length; row++)
        {
            for (int col = 0; col < settings.Outline.Powers.Length; col++)
            {
                pens.Add(PenSetting.FromPercent(settings.Outline.Speeds[row], settings.Outline.Powers[col]));
                outlines.Add((pens.Count, settings.MarginMm + (col + fillColumns) * step, settings.MarginMm + row * step));
                legend.AppendLine($"{pens.Count,3}  outline  {settings.Outline.Powers[col],5}  {settings.Outline.Speeds[row],5}  column {col + fillColumns + 1}, row {row + 1}");
            }
        }
        int cutoutPen = 0;
        if (settings.Cutout.Enabled)
        {
            pens.Add(PenSetting.FromPercent(settings.Cutout.Speed, settings.Cutout.Power));
            cutoutPen = pens.Count;
            legend.AppendLine($"{cutoutPen,3}  cutout   {settings.Cutout.Power,5}  {settings.Cutout.Speed,5}  outer rectangle, cut last");
        }

        (double widthMm, double heightMm) = Size(settings);
        JobWriter job = new(settings.Dpi, "MercuryTest", pens, JobOptions.For(settings.EngraveOrder));

        // Front to back: the front row of squares first, so smoke drifts over squares still to come.
        if (settings.EngraveOrder == EngraveOrder.FrontToBack)
            fills = [.. fills.OrderByDescending(f => f.Ymm).ThenBy(f => f.Pen)];
        foreach ((int pen, double xMm, double yMm) in fills)
            job.FillRect(pen, Px(settings.OriginXmm + xMm), Px(settings.OriginYmm + yMm), cell, cell);
        foreach ((int pen, double xMm, double yMm) in outlines)
            job.CutPath(pen, Box(Px(settings.OriginXmm + xMm), Px(settings.OriginYmm + yMm), cell, cell));
        if (cutoutPen != 0)
            job.CutPath(cutoutPen, Box(Px(settings.OriginXmm), Px(settings.OriginYmm), Px(widthMm), Px(heightMm)));

        legend.AppendLine();
        legend.AppendLine($"Pattern: {widthMm:0.#} x {heightMm:0.#} mm, top-left corner at {settings.OriginXmm:0.#}, {settings.OriginYmm:0.#} mm from home. {settings.Dpi} DPI.");

        int? parkAtPageX = settings.ParkTopRight ? Px(settings.OriginXmm + widthMm + 10) : null;
        return new LaserJob(job.Finish(parkAtPageX), legend.ToString());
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

    private static PixelPoint[] Box(int left, int top, int width, int height) =>
        [(left, top), (left + width, top), (left + width, top + height), (left, top + height), (left, top)];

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

        IEnumerable<double> powers = settings.Fill.Powers.Concat(settings.Outline.Powers).Append(settings.Cutout.Power);
        IEnumerable<double> speeds = settings.Fill.Speeds.Concat(settings.Outline.Speeds).Append(settings.Cutout.Speed);
        Require(powers.All(p => p is >= 0 and <= 100), "Powers must be 0 to 100.");
        Require(speeds.All(v => v is >= 0.1 and <= 100), "Speeds must be 0.1 to 100.");
        Require(settings.CellMm > 0 && settings.GapMm >= 0 && settings.MarginMm >= 0, "Sizes must be positive.");

        (double widthMm, double heightMm) = Size(settings);
        Require(settings.OriginXmm >= 0 && settings.OriginYmm >= 0, "The origin must not be negative.");
        Require(settings.OriginXmm + widthMm + (settings.ParkTopRight ? 10 : 0) <= MercuryMachine.TableXmm
                && settings.OriginYmm + heightMm <= MercuryMachine.TableYmm,
                $"The pattern ({widthMm:0.#} x {heightMm:0.#} mm) does not fit on the {MercuryMachine.TableXmm} x {MercuryMachine.TableYmm} mm table from that origin.");
    }
}
