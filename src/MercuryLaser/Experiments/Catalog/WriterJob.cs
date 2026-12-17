using System.Globalization;
using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Helpers for experiments that write their job with <see cref="JobWriter"/> directly,
/// because <see cref="JobBuilder"/> cannot produce their commands. They make the picture,
/// the report and the table check that <see cref="JobBuilder"/> would otherwise give.
/// </summary>
internal static class WriterJob
{
    /// <summary>Millimetres as whole page pixels at <paramref name="dpi"/>.</summary>
    public static int Px(double mm, int dpi) => (int)Math.Round(mm * dpi / 25.4);

    /// <summary>A run of points in millimetres as whole page pixels.</summary>
    public static List<PixelPoint> Pixels(IEnumerable<Point2> mm, int dpi) =>
        mm.Select(p => new PixelPoint(Px(p.X, dpi), Px(p.Y, dpi))).ToList();

    /// <summary>A closed square outline in millimetres, top-left corner first, clockwise on the table.</summary>
    public static List<Point2> Square(double leftMm, double topMm, double sizeMm) =>
    [
        new Point2(leftMm, topMm), new Point2(leftMm + sizeMm, topMm), new Point2(leftMm + sizeMm, topMm + sizeMm),
        new Point2(leftMm, topMm + sizeMm), new Point2(leftMm, topMm),
    ];

    /// <summary>The bed in use: the settings' size, never more than the head can reach.</summary>
    public static (double WidthMm, double DepthMm) Bed(LaserSettings settings) =>
        (Math.Min(settings.WorkspaceWidthMm, MercuryMachine.TableXmm), Math.Min(settings.WorkspaceHeightMm, MercuryMachine.TableYmm));

    /// <summary>
    /// Refuses a job that would reach past the bed, with the same mark as <see cref="JobBuilder"/>'s
    /// refusal, so <see cref="ExperimentStep.BuildJob"/> words it for an experiment.
    /// </summary>
    public static void CheckOnBed(LaserSettings settings, double leftMm, double topMm, double rightMm, double bottomMm)
    {
        (double width, double depth) = Bed(settings);
        if (leftMm >= -0.01 && topMm >= -0.01 && rightMm <= width + 0.01 && bottomMm <= depth + 0.01) return;
        InvalidOperationException offBed = new("This step does not fit on the table with these numbers. Tell Chris.");
        offBed.Data[JobBuilder.OffBedKey] = true;
        throw offBed;
    }

    /// <summary>Where the head parks at the end, as <see cref="JobBuilder"/> does it: 10 mm right of the work, or nowhere.</summary>
    public static int? ParkX(LaserSettings settings, double rightMm, int dpi) =>
        settings.ParkTopRight ? Px(Math.Min(rightMm + 10, MercuryMachine.TableXmm), dpi) : null;

    /// <summary>One pen's line work in the picture: outlines in millimetres from the home corner.</summary>
    public static PictureShape Lines(int pen, params IReadOnlyList<Point2>[] outlines) =>
        new(pen, null, Filled: false, EvenOdd: false, outlines);

    /// <summary>A finished job with its picture and a short report, laid out like <see cref="JobBuilder"/>'s.</summary>
    public static LaserJob Make(LaserSettings settings, byte[] bytes, IReadOnlyList<PenSummary> pens,
                                IReadOnlyList<PictureShape> shapes, string placement, IReadOnlyList<string> notes)
    {
        (double width, double depth) = Bed(settings);
        StringBuilder report = new();
        report.AppendLine("Pen  Name          Kind     Power  Speed %  Work");
        foreach (PenSummary pen in pens)
        {
            report.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"{pen.Number,3}  {pen.Name,-12}  {pen.Kind,-7}  {pen.Power,5:0.#}  {pen.Speed,7:0.#}  {pen.Work}"));
        }

        report.AppendLine();
        report.AppendLine(placement);
        foreach (string note in notes) report.AppendLine($"Note: {note}");
        return new LaserJob(bytes, report.ToString())
        {
            Pens = pens,
            Placement = placement,
            Notes = notes,
            Picture = new JobPicture(width, depth, shapes),
        };
    }
}
