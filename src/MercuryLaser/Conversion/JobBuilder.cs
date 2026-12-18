using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Geometry;
using MercuryLaser.Imaging;
using MercuryLaser.Machine;

namespace MercuryLaser.Conversion;

/// <summary>
/// The shared back end: takes the work for each pen and produces the job and its report.
/// All engraving is done first (in pen order), then all cuts (in pen order).
/// </summary>
public static class JobBuilder
{
    /// <param name="name">The job name sent to the laser.</param>
    /// <param name="pens">Pen 1, 2, ... in the order they should run.</param>
    /// <param name="notes">
    /// Things the person should look at: what was skipped, changed or cannot be trusted.
    /// They go in the report and are the job's <see cref="LaserJob.Warnings"/>.
    /// </param>
    /// <param name="allowMove">Whether the moveTopLeftTo settings may reposition the drawing.</param>
    /// <param name="readAs">One line on how the file was read. In the report, but not a warning.</param>
    /// <param name="units">The units to write speeds and sizes in. Null means mm/s and mm. The job is the same either way.</param>
    public static LaserJob Build(LaserSettings settings, string name, IReadOnlyList<PenWork> pens,
                                 IReadOnlyList<string> notes, bool allowMove, string? readAs = null,
                                 DisplayUnits? units = null)
    {
        DisplayUnits shown = units ?? DisplayUnits.Default;
        DistanceUnit distance = shown.Distance;
        Validate(pens);

        double mmPerPixel = 25.4 / settings.Dpi;
        (Point2 min, Point2 max) = Bounds(pens);
        Point2 shift = allowMove ? ShiftFor(settings, min) : new Point2(0, 0);

        double leftMm = (min.X + shift.X) * mmPerPixel, topMm = (min.Y + shift.Y) * mmPerPixel;
        double rightMm = (max.X + shift.X) * mmPerPixel, bottomMm = (max.Y + shift.Y) * mmPerPixel;
        // The bed from the settings, never more than the head can reach.
        double bedWidthMm = Math.Min(settings.WorkspaceWidthMm, MercuryMachine.TableXmm);
        double bedDepthMm = Math.Min(settings.WorkspaceHeightMm, MercuryMachine.TableYmm);
        if (leftMm < -0.01 || topMm < -0.01 || rightMm > bedWidthMm + 0.01 || bottomMm > bedDepthMm + 0.01)
        {
            throw new InvalidOperationException(
                $"The drawing spans {distance.Number(leftMm)} to {distance.Write(rightMm)} across and " +
                $"{distance.Number(topMm)} to {distance.Write(bottomMm)} down, " +
                $"which is off the {distance.Size(bedWidthMm, bedDepthMm)} bed. " +
                "Move it in LightBurn, or check the bed size in Settings.");
        }

        List<PenSetting> penTable = pens.Select(p => PenSetting.FromPercent(p.Speed, p.Power)).ToList();
        JobWriter job = new(settings.Dpi, name, penTable);
        List<List<string>> workDone = pens.Select(_ => new List<string>()).ToList();

        // The laser takes one raster mode per job, so one depth picture puts all the engraving in 3D mode.
        bool depth = pens.Any(p => p.Images.Any(image => image.IsDepth));
        for (int i = 0; i < pens.Count; i++)
        {
            if (!pens[i].Engraves) continue;
            workDone[i].Add(Engrave(job, i + 1, pens[i], shift, mmPerPixel, distance, depth));
        }
        for (int i = 0; i < pens.Count; i++)
        {
            if (pens[i].Cuts.Count == 0) continue;
            workDone[i].Add(Cut(job, i + 1, pens[i], shift));
        }

        List<PenSummary> summaries = pens.Select((pen, i) => new PenSummary(
            i + 1, pen.Name, pen.Detail, pen.Power, pen.Speed, pen.Passes,
            workDone[i].Count > 0 ? string.Join(", ", workDone[i]) : PenSummary.NotUsed, pen.Color,
            pen.SpeedMmPerSecond)).ToList();
        string placement = $"Drawing: {distance.Size(rightMm - leftMm, bottomMm - topMm)}, " +
                           $"top-left corner at {distance.Number(leftMm)}, {distance.Write(topMm)} from the laser's home corner. " +
                           $"{settings.Dpi} DPI.";

        // Park the head 10 mm past the right edge of the work, so the piece is clear.
        int? parkAtPageX = settings.ParkTopRight
            ? (int)Math.Round(Math.Min(rightMm + 10, MercuryMachine.TableXmm) * settings.Dpi / 25.4)
            : null;
        List<string> allNotes = readAs is null ? [.. notes] : [.. notes, readAs];
        return new LaserJob(job.Finish(parkAtPageX), ReportText(summaries, placement, allNotes, shown.Speed))
        {
            Units = shown,
            Pens = summaries,
            Placement = placement,
            Notes = allNotes,
            Warnings = [.. notes],
            Picture = PictureOf(pens, shift, mmPerPixel, bedWidthMm, bedDepthMm),
        };
    }

    /// <summary>The placed shapes in millimetres on the bed: engraved areas first, then cut lines.</summary>
    private static JobPicture PictureOf(IReadOnlyList<PenWork> pens, Point2 shift, double mmPerPixel, double bedWidthMm, double bedDepthMm)
    {
        IReadOnlyList<Point2> OnTable(List<Point2> points) =>
            points.Select(p => new Point2((p.X + shift.X) * mmPerPixel, (p.Y + shift.Y) * mmPerPixel)).ToList();

        List<PictureShape> shapes = [];
        for (int i = 0; i < pens.Count; i++)
        {
            foreach (FillRegion region in pens[i].Fills)
                shapes.Add(new PictureShape(i + 1, pens[i].Color, Filled: true, region.EvenOdd, region.Rings.Select(OnTable).ToList()));
            // A picture is shown as the area it covers, not its dots.
            foreach (PlacedImage image in pens[i].Images)
                shapes.Add(new PictureShape(i + 1, pens[i].Color, Filled: true, EvenOdd: true, [OnTable(image.Corners)]));
        }
        for (int i = 0; i < pens.Count; i++)
        {
            if (pens[i].Cuts.Count > 0)
                shapes.Add(new PictureShape(i + 1, pens[i].Color, Filled: false, EvenOdd: false, pens[i].Cuts.Select(OnTable).ToList()));
        }
        return new JobPicture(bedWidthMm, bedDepthMm, shapes);
    }

    /// <summary>The whole description as plain text, for the command line.</summary>
    private static string ReportText(List<PenSummary> pens, string placement, IReadOnlyList<string> notes, SpeedUnit unit)
    {
        StringBuilder report = new();
        report.AppendLine($"Pen  Name        Kind     Power  {unit.Label,6}  Speed %  Passes  Work");
        foreach (PenSummary pen in pens)
        {
            report.AppendLine($"{pen.Number,3}  {pen.Name,-10}  {pen.Kind,-7}  {pen.Power,5:0.#}  " +
                              $"{pen.SpeedIn(unit),6}  {pen.Speed,7:0.#}  {pen.Passes,6}  {pen.Work}");
        }
        report.AppendLine();
        report.AppendLine(placement);
        foreach (string note in notes) report.AppendLine($"Note: {note}");
        return report.ToString();
    }

    private static void Validate(IReadOnlyList<PenWork> pens)
    {
        if (pens.All(p => !p.HasWork))
            throw new InvalidOperationException("Nothing to do: the drawing has nothing to cut or engrave.");
        if (pens.Count > MercuryMachine.Pens)
        {
            throw new InvalidOperationException(
                $"The drawing uses {pens.Count} different settings. The laser can hold {MercuryMachine.Pens} in one job.");
        }
        foreach (PenWork pen in pens)
        {
            if (pen.Power is < 0 or > 100 || pen.Speed is < 0.1 or > 100)
                throw new InvalidOperationException($"\"{pen.Name}\": power must be 0 to 100 and speed 0.1 to 100.");
        }
    }

    /// <summary>The smallest box around everything any pen touches, in page pixels.</summary>
    private static (Point2 Min, Point2 Max) Bounds(IReadOnlyList<PenWork> pens)
    {
        List<Point2> all = pens
            .SelectMany(p => p.Fills.SelectMany(f => f.Rings).Concat(p.Cuts).Concat(p.Images.Select(image => image.Corners)))
            .SelectMany(ring => ring).ToList();
        return (new Point2(all.Min(p => p.X), all.Min(p => p.Y)), new Point2(all.Max(p => p.X), all.Max(p => p.Y)));
    }

    /// <summary>How far to move the drawing so its top-left corner lands on the moveTopLeftTo spot, if one is set.</summary>
    private static Point2 ShiftFor(LaserSettings settings, Point2 topLeft)
    {
        if (settings.MoveTopLeftToXmm is not double xMm || settings.MoveTopLeftToYmm is not double yMm)
            return new Point2(0, 0);
        return new Point2(xMm * settings.Dpi / 25.4 - topLeft.X, yMm * settings.Dpi / 25.4 - topLeft.Y);
    }

    /// <summary>Draws all of a pen's fills and pictures into one bitmap and engraves it, once per pass.</summary>
    private static string Engrave(JobWriter job, int penNumber, PenWork pen, Point2 shift, double mmPerPixel,
                                  DistanceUnit distance, bool depth)
    {
        List<FillRegion> placed = pen.Fills
            .Select(f => new FillRegion(f.Rings.Select(ring => Place(ring, shift)).ToList(), f.EvenOdd)).ToList();
        List<PlacedImage> images = pen.Images.Select(image => image.MovedBy(shift)).ToList();
        List<Point2> points = placed.SelectMany(f => f.Rings).SelectMany(ring => ring)
            .Concat(images.SelectMany(image => image.Corners)).ToList();

        int left = Math.Max(0, (int)Math.Floor(points.Min(p => p.X)));
        int top = Math.Max(0, (int)Math.Floor(points.Min(p => p.Y)));
        int width = (int)Math.Ceiling(points.Max(p => p.X)) - left + 1;
        int height = (int)Math.Ceiling(points.Max(p => p.Y)) - top + 1;

        MonoBitmap bitmap = new(width, height);
        foreach (FillRegion region in placed)
            PolygonRasterizer.Fill(bitmap, left, top, region.Rings, region.EvenOdd);
        foreach (PlacedImage image in images)
        {
            if (image.Dither is DitherMethod dither)
                ImageRasterizer.Draw(bitmap, left, top, image.Pixels, image.ImageToPage, dither);
        }

        DepthBitmap? levels = null;
        if (depth)
        {
            // Fills and dots burn at the pen's full power, as they would in an ordinary job.
            levels = new DepthBitmap(width, height);
            levels.DeepenWhereSet(bitmap);
            foreach (PlacedImage image in images.Where(image => image.IsDepth))
                ImageRasterizer.DrawDepth(levels, left, top, image.Pixels, image.ImageToPage, image.WhiteLevel);
        }

        for (int pass = 0; pass < pen.Passes; pass++)
        {
            if (levels is not null) job.EngraveDepth(penNumber, left, top, levels);
            else job.EngraveBitmap(penNumber, left, top, bitmap);
        }
        return $"engrave {distance.Size(width * mmPerPixel, height * mmPerPixel)}";
    }

    /// <summary>Rounds a pen's cut paths to whole pixels and cuts them, once per pass.</summary>
    private static string Cut(JobWriter job, int penNumber, PenWork pen, Point2 shift)
    {
        for (int pass = 0; pass < pen.Passes; pass++)
        {
            foreach (List<Point2> path in pen.Cuts)
            {
                IEnumerable<PixelPoint> pixels = Place(path, shift).Select(p => new PixelPoint(
                    Math.Max(0, (int)Math.Round(p.X)), Math.Max(0, (int)Math.Round(p.Y))));
                job.CutPath(penNumber, PathSimplifier.Simplify(pixels));
            }
        }
        return $"cut {pen.Cuts.Count} path(s)";
    }

    private static List<Point2> Place(List<Point2> points, Point2 shift) =>
        points.Select(p => new Point2(p.X + shift.X, p.Y + shift.Y)).ToList();
}
