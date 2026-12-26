using System.Globalization;
using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Helpers for experiments that write their job with <see cref="JobWriter"/> directly,
/// because <see cref="JobBuilder"/> cannot produce their commands. They make the picture,
/// and the report, and use <see cref="JobBuilder"/>'s own table check and park.
/// </summary>
internal static class WriterJob
{
    /// <summary>Millimetres as whole page pixels at <paramref name="dpi"/>.</summary>
    public static int Px(double mm, int dpi) => (int)Math.Round(Length.Pixels(mm, dpi));

    /// <summary>A run of points in millimetres as whole page pixels.</summary>
    public static List<PixelPoint> Pixels(IEnumerable<Point2> mm, int dpi) =>
        mm.Select(p => new PixelPoint(Px(p.X, dpi), Px(p.Y, dpi))).ToList();

    /// <summary>A closed square outline in millimetres, top-left corner first, clockwise on the table.</summary>
    public static List<Point2> Square(double leftMm, double topMm, double sizeMm) => Rectangle(leftMm, topMm, sizeMm, sizeMm);

    /// <summary>The same for a rectangle.</summary>
    public static List<Point2> Rectangle(double leftMm, double topMm, double widthMm, double depthMm) =>
    [
        new Point2(leftMm, topMm), new Point2(leftMm + widthMm, topMm), new Point2(leftMm + widthMm, topMm + depthMm),
        new Point2(leftMm, topMm + depthMm), new Point2(leftMm, topMm),
    ];

    /// <summary>Refuses work that reaches past the bed, with <see cref="JobBuilder"/>'s own check and message.</summary>
    public static void CheckOnBed(LaserSettings settings, double leftMm, double topMm, double rightMm, double bottomMm) =>
        JobBuilder.CheckOnBed(JobBuilder.Bed(settings), leftMm, topMm, rightMm, bottomMm, DistanceUnit.Millimetres);

    /// <summary>Where the head parks at the end, as <see cref="JobBuilder"/> does it.</summary>
    public static int? ParkX(LaserSettings settings, double rightMm, int dpi) => JobBuilder.ParkAtPageX(settings, rightMm, dpi);

    /// <summary>One pen's line work in the picture: outlines in millimetres from the home corner.</summary>
    public static PictureShape Lines(int pen, params IReadOnlyList<Point2>[] outlines) =>
        new(pen, null, Filled: false, EvenOdd: false, outlines);

    /// <summary>One pen's filled box in the picture, in millimetres from the home corner.</summary>
    public static PictureShape FilledBox(int pen, double leftMm, double topMm, double widthMm, double depthMm) =>
        new(pen, null, Filled: true, EvenOdd: false,
        [Rectangle(leftMm, topMm, widthMm, depthMm)]);

    /// <summary>A finished job with its picture and a short report, laid out like <see cref="JobBuilder"/>'s.</summary>
    public static LaserJob Make(LaserSettings settings, byte[] bytes, IReadOnlyList<PenSummary> pens,
                                IReadOnlyList<PictureShape> shapes, string placement, IReadOnlyList<string> notes)
    {
        BedInUse bed = JobBuilder.Bed(settings);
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
            Picture = new JobPicture(bed.WidthMm, bed.DepthMm, shapes),
        };
    }
}
