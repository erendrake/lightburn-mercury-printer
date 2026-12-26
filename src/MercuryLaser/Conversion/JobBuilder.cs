using MercuryLaser.Configuration;
using MercuryLaser.Geometry;
using MercuryLaser.Imaging;
using MercuryLaser.Machine;

namespace MercuryLaser.Conversion;

/// <summary>
/// The shared back end: takes the work for each pen and produces the job and its report.
/// All engraving is done first, then all cuts. Engraving goes in pen order, or with
/// <see cref="EngraveOrder.FrontToBack"/> front of the table first, whatever the pen.
/// Cuts go in pen order, with what lies inside an outline cut before the outline (see <see cref="CutOrder"/>).
/// </summary>
public static class JobBuilder
{
    /// <summary>The key in <see cref="Exception.Data"/> that marks the "drawing is off the bed" refusal.</summary>
    public const string OffBedKey = "OffBed";

    /// <summary>
    /// How far a cut may stray from the drawn curve, in millimetres, to be made of fewer and longer
    /// pieces. Less than a pixel at any resolution up to 600 DPI (docs/decisions.md, D71).
    /// </summary>
    public const double CurveToleranceMm = 0.03;

    /// <param name="name">The job name sent to the laser.</param>
    /// <param name="pens">Pen 1, 2, ... in the order they should run.</param>
    /// <param name="notes">
    /// Things the person should look at: what was skipped, changed or cannot be trusted.
    /// They go in the report and are the job's <see cref="LaserJob.Warnings"/>.
    /// </param>
    /// <param name="allowMove">Whether the moveTopLeftTo settings may reposition the drawing.</param>
    /// <param name="readAs">One line on how the file was read. In the report, but not a warning.</param>
    /// <param name="units">The units to write speeds and sizes in. Null means mm/s and mm. The job is the same either way.</param>
    /// <param name="options">
    /// How to write the job. Null means <see cref="JobOptions.Default"/>. When any pen has air off,
    /// the air mask comes from the pens and <see cref="JobOptions.AirMask"/> is not used.
    /// When null, <see cref="LaserSettings.EngraveOrder"/> applies: front to back turns on
    /// <see cref="JobOptions.BottomUp"/> and sends fills front edge first. Options passed in are
    /// used exactly as given and the engrave order setting is not applied, so an experiment step
    /// that sets its own row form gets that form whatever the settings say.
    /// </param>
    /// <param name="cutOrder">How to order the cuts. LightBurn files say; the default is LightBurn's own default.</param>
    public static LaserJob Build(LaserSettings settings, string name, IReadOnlyList<PenWork> pens,
                                 IReadOnlyList<string> notes, bool allowMove, string? readAs = null,
                                 DisplayUnits? units = null, JobOptions? options = null,
                                 CutOrder cutOrder = CutOrder.InnerFirstInEachLayer)
    {
        DisplayUnits shown = units ?? DisplayUnits.Default;
        DistanceUnit distance = shown.Distance;
        Validate(pens);

        double mmPerPixel = Length.MillimetresPerInch / settings.Dpi;
        (Point2 min, Point2 max) = Bounds(pens);
        Point2 shift = allowMove ? ShiftFor(settings, min) : new Point2(0, 0);

        double leftMm = (min.X + shift.X) * mmPerPixel, topMm = (min.Y + shift.Y) * mmPerPixel;
        double rightMm = (max.X + shift.X) * mmPerPixel, bottomMm = (max.Y + shift.Y) * mmPerPixel;
        BedInUse bed = Bed(settings);
        CheckOnBed(bed, leftMm, topMm, rightMm, bottomMm, distance);
        double bedWidthMm = bed.WidthMm, bedDepthMm = bed.DepthMm;

        List<PenSetting> penTable = pens.Select(p => PenSetting.FromPercent(p.Speed, p.Power)).ToList();
        EngraveOrder order = options is null ? settings.EngraveOrder : EngraveOrder.BackToFront;
        JobOptions written = options ?? JobOptions.For(order);
        if (pens.Any(p => !p.AirWhileEngraving))
        {
            int mask = 65535;
            for (int i = 0; i < pens.Count; i++)
            {
                if (!pens[i].AirWhileEngraving) mask &= ~(1 << i);
            }
            written = written with { AirMask = mask };
        }
        JobWriter job = new(settings.Dpi, name, penTable, written);
        List<List<string>> workDone = pens.Select(_ => new List<string>()).ToList();

        // The laser takes one raster mode per job, so one depth picture puts all the engraving in 3D mode.
        bool depth = pens.Any(p => p.Images.Any(image => image.IsDepth));
        List<EngraveArea> areas = [];
        for (int i = 0; i < pens.Count; i++)
        {
            if (!pens[i].Engraves) continue;
            EngraveArea area = Rasterize(i + 1, pens[i], shift, depth, penTable[i].PowerPercent);
            areas.Add(area);
            workDone[i].Add($"engrave {distance.Size(area.Bitmap.Width * mmPerPixel, area.Bitmap.Height * mmPerPixel)}");
        }
        if (order == EngraveOrder.FrontToBack) areas = FrontFirst(areas);
        foreach (EngraveArea area in areas)
        {
            for (int pass = 0; pass < pens[area.Pen - 1].Passes; pass++)
            {
                if (area.Levels is not null) job.EngraveGray(area.Pen, area.Left, area.Top, area.Levels);
                else job.EngraveBitmap(area.Pen, area.Left, area.Top, area.Bitmap);
            }
        }
        List<CutItem> cuts = CutPlanner.Plan(pens, shift, cutOrder);
        foreach (List<CutItem> run in CutPlanner.RunsOfOnePen(cuts))
        {
            for (int pass = 0; pass < pens[run[0].Pen - 1].Passes; pass++)
            {
                foreach (CutItem cut in run) job.CutPath(cut.Pen, ToPixels(cut.Path, pens[cut.Pen - 1].KeepEveryPoint, settings.Dpi));
            }
        }
        for (int i = 0; i < pens.Count; i++)
        {
            if (pens[i].Cuts.Count > 0) workDone[i].Add($"cut {pens[i].Cuts.Count} path(s)");
        }
        List<string> warnings = [.. notes, .. CutPlanner.OutlinesCutTooEarly(cuts, pens)];

        List<PenSummary> summaries = pens.Select((pen, i) => new PenSummary(
            i + 1, pen.Name, pen.Detail, pen.Power, pen.Speed, pen.Passes,
            workDone[i].Count > 0 ? string.Join(", ", workDone[i]) : PenSummary.NotUsed, pen.Color,
            pen.SpeedMmPerSecond)).ToList();
        string placement = $"Drawing: {distance.Size(rightMm - leftMm, bottomMm - topMm)}, " +
                           $"top-left corner at {distance.Number(leftMm)}, {distance.Write(topMm)} from the laser's home corner. " +
                           $"{settings.Dpi} DPI.";

        int? parkAtPageX = ParkAtPageX(settings, rightMm, settings.Dpi);
        List<string> allNotes = readAs is null ? [.. warnings] : [.. warnings, readAs];
        return new LaserJob(job.Finish(parkAtPageX), JobReport.Text(summaries, placement, allNotes, shown.Speed))
        {
            Units = shown,
            Pens = summaries,
            Placement = placement,
            Notes = allNotes,
            Warnings = warnings,
            Picture = PictureOf(pens, shift, mmPerPixel, bedWidthMm, bedDepthMm),
        };
    }

    /// <summary>The bed from the settings, never more than the head can reach.</summary>
    internal static BedInUse Bed(LaserSettings settings) =>
        new(Math.Min(settings.WorkspaceWidthMm, MercuryMachine.TableXmm), Math.Min(settings.WorkspaceHeightMm, MercuryMachine.TableYmm));

    /// <summary>
    /// Refuses work that reaches past the bed. The refusal is marked with <see cref="OffBedKey"/>
    /// so that an experiment can swap the LightBurn advice for its own.
    /// </summary>
    internal static void CheckOnBed(BedInUse bed, double leftMm, double topMm, double rightMm, double bottomMm, DistanceUnit distance)
    {
        if (leftMm >= -0.01 && topMm >= -0.01 && rightMm <= bed.WidthMm + 0.01 && bottomMm <= bed.DepthMm + 0.01) return;
        InvalidOperationException offBed = new(
            $"The drawing spans {distance.Number(leftMm)} to {distance.Write(rightMm)} across and " +
            $"{distance.Number(topMm)} to {distance.Write(bottomMm)} down, " +
            $"which is off the {distance.Size(bed.WidthMm, bed.DepthMm)} bed. " +
            "Move it in LightBurn, or check the bed size in Settings.");
        offBed.Data[OffBedKey] = true;
        throw offBed;
    }

    /// <summary>
    /// Where the head parks at the end: 10 mm past the right edge of the work, so the piece is
    /// clear, in page pixels at <paramref name="dpi"/>. Null when the settings say not to park.
    /// </summary>
    internal static int? ParkAtPageX(LaserSettings settings, double rightMm, int dpi) =>
        settings.ParkTopRight ? (int)Math.Round(Math.Min(rightMm + 10, MercuryMachine.TableXmm) * dpi / Length.MillimetresPerInch) : null;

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
            if (pen.HasWork && PenSetting.FromPercent(pen.Speed, pen.Power).PowerPercent == 0)
            {
                throw new InvalidOperationException(
                    $"\"{pen.Name}\" has its power at 0, but the laser does not turn off at 0 and would still burn. " +
                    "Give it a power, or leave it out.");
            }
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
        return new Point2(Length.Pixels(xMm, settings.Dpi) - topLeft.X, Length.Pixels(yMm, settings.Dpi) - topLeft.Y);
    }

    /// <summary>Draws all of a pen's fills and pictures into one bitmap, placed on the page.</summary>
    /// <param name="depth">The job is in 3D mode: also work out a burn level for every pixel.</param>
    private static EngraveArea Rasterize(int penNumber, PenWork pen, Point2 shift, bool depth, int penPower)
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
        if (!depth) return new EngraveArea(penNumber, left, top, bitmap);

        // Fills and dots burn at the pen's full power, as they would in an ordinary job.
        GrayBitmap levels = new(width, height);
        levels.DeepenWhereSet(bitmap, MercuryMachine.DepthByte(MercuryMachine.DeepestLevel, penPower));
        foreach (PlacedImage image in images.Where(image => image.IsDepth))
            ImageRasterizer.DrawDepth(levels, left, top, image.Pixels, image.ImageToPage, image.WhiteLevel, penPower);
        return new EngraveArea(penNumber, left, top, levels.Inked(), levels);
    }

    /// <summary>
    /// Splits every pen's picture at its blank rows and puts the pieces front edge first,
    /// so a box at the front is done before a box behind it even when they are different
    /// pens. Pieces whose front edges line up go in pen order.
    /// </summary>
    private static List<EngraveArea> FrontFirst(List<EngraveArea> areas) =>
        areas.SelectMany(area => area.Bitmap.InkedBands().Select(band =>
                 new EngraveArea(area.Pen, area.Left, area.Top + band.First, area.Bitmap.Rows(band), area.Levels?.Rows(band))))
             .OrderByDescending(area => area.Top + area.Bitmap.Height)
             .ThenBy(area => area.Pen)
             .ToList();

    /// <summary>
    /// A cut path rounded to whole pixels, with repeated and in-line points dropped and curves
    /// in pieces as long as <see cref="CurveToleranceMm"/> allows, unless the pen keeps every point.
    /// </summary>
    private static List<PixelPoint> ToPixels(List<Point2> path, bool keepEveryPoint, int dpi)
    {
        List<Point2> kept = keepEveryPoint ? path : PathSimplifier.Straighten(path, CurveToleranceMm * dpi / Length.MillimetresPerInch);
        IEnumerable<PixelPoint> pixels = kept.Select(p => new PixelPoint(Math.Max(0, (int)Math.Round(p.X)), Math.Max(0, (int)Math.Round(p.Y))));
        return keepEveryPoint ? pixels.ToList() : PathSimplifier.Simplify(pixels);
    }

    /// <summary>The points moved by <paramref name="shift"/>: from where the drawing has them to where they go on the page.</summary>
    internal static List<Point2> Place(List<Point2> points, Point2 shift) =>
        points.Select(p => new Point2(p.X + shift.X, p.Y + shift.Y)).ToList();
}
