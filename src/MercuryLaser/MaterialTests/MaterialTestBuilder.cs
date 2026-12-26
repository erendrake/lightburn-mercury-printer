using System.Globalization;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.MaterialTests;

/// <summary>
/// Turns a <see cref="MaterialTestSpec"/> into jobs. Every square has the speed and power a
/// LightBurn layer with those numbers would get, through the same <see cref="JobBuilder"/>, so
/// what looks good on the test can be typed into LightBurn.
///
/// Columns rise to the right. The gentlest row (fastest, weakest, fewest passes) is at the front
/// and burns first: the air runs from front to back, so soot from the strong rows blows away from
/// the clean ones (D66). The numbers and names are at the left and the front, as thin lines, and
/// come last with the border after them.
///
/// Settings are sent once per job (D67), so a test that needs more than 16 becomes several jobs
/// for the same piece. Filled squares can use 3D mode instead (<see cref="ShadedSquares"/>).
/// </summary>
public static class MaterialTestBuilder
{
    public const int MostRowsOrColumns = 20;
    public const int MostPasses = 20;
    public const double SmallestSquareMm = 2;
    public const double BiggestSquareMm = 50;
    public const double SmallestGapMm = 0.5;
    public const double BiggestGapMm = 20;

    private const double BiggestDotMm = 0.4;        // the text is made of dots: this makes it 2.4 mm high
    private const double TextGapMm = 1.5;
    private const double BorderGapMm = 3;

    /// <summary>Firmware 2.28 engraves no slower than this. Dad's laser has 1.42, where it has not been timed.</summary>
    private const double SlowestFillPercent = 3;

    /// <param name="units">The units LightBurn shows. The speeds on the test are in them. Null means mm/s and mm.</param>
    public static MaterialTest Build(LaserSettings settings, MaterialTestSpec spec, DisplayUnits? units = null)
    {
        DisplayUnits shown = units ?? DisplayUnits.Default;
        Validate(spec);
        IReadOnlyList<double> columns = Values(spec.Columns, shown.Speed);
        IReadOnlyList<double> rows = Values(spec.Rows, shown.Speed);
        if (spec.Rows.Param == MaterialTestParam.Speed) rows = [.. rows.Reverse()];     // the fastest is the gentlest

        LaserSettings used = settings.Copy();
        if (spec.Mode == MaterialTestMode.Fill) used.Dpi = spec.FillDpi;
        BedInUse bed = JobBuilder.Bed(used);

        // Laid out with the back left square at 0, 0, then moved to where it was asked for.
        List<List<Point2>> text = spec.Text.Enabled ? Text(spec, rows, columns, shown.Speed) : [];
        double columnPitch = spec.Columns.SizeMm + spec.GapMm, rowPitch = spec.Rows.SizeMm + spec.GapMm;
        double gridWidth = columns.Count * columnPitch - spec.GapMm, gridDepth = rows.Count * rowPitch - spec.GapMm;
        double room = spec.Border.Enabled ? BorderGapMm : 0;
        List<Point2> all = [new(0, 0), new(gridWidth, gridDepth), .. text.SelectMany(stroke => stroke)];
        double minX = all.Min(p => p.X) - room, minY = all.Min(p => p.Y) - room;
        double width = all.Max(p => p.X) + room - minX, depth = all.Max(p => p.Y) + room - minY;
        double left = spec.CenterXmm - width / 2, top = bed.DepthMm - spec.CenterYmm - depth / 2;
        CheckOnBed(bed, left, top, width, depth, shown.Distance);
        Point2 OnTable(Point2 p) => new(p.X - minX + left, p.Y - minY + top);

        double Px(double mm) => Math.Round(Length.Pixels(mm, used.Dpi));
        List<Point2> Box(Point2 backLeftMm, double widthMm, double depthMm)
        {
            double x = Px(backLeftMm.X), y = Px(backLeftMm.Y), w = Px(widthMm), d = Px(depthMm);
            return [new(x, y), new(x + w, y), new(x + w, y + d), new(x, y + d), new(x, y)];
        }

        // Squares the laser cannot tell apart share a setting. The front row, which is first, is the last one from the back.
        List<PenWork> pens = [], lines = [];
        ShadedSquares shaded = new();
        Dictionary<(PenSetting Setting, int Passes), PenWork> bySetting = [];
        for (int row = 0; row < rows.Count; row++)
        {
            for (int column = 0; column < columns.Count; column++)
            {
                double Value(MaterialTestParam param, double otherwise) =>
                    spec.Rows.Param == param ? rows[row] : spec.Columns.Param == param ? columns[column] : otherwise;

                PenWork square = Pen($"Row {row + 1}, column {column + 1}", spec.Mode.ToString(),
                    Value(MaterialTestParam.Speed, spec.SpeedMmPerSecond), Value(MaterialTestParam.Power, spec.Power),
                    (int)Value(MaterialTestParam.Passes, spec.Passes));
                (PenSetting Setting, int Passes) key = (PenSetting.FromPercent(square.Speed, square.Power), square.Passes);
                if (!bySetting.TryGetValue(key, out PenWork? pen))
                {
                    bySetting[key] = pen = square;
                    pens.Add(pen);
                }

                Point2 corner = OnTable(new Point2(column * columnPitch, (rows.Count - 1 - row) * rowPitch));
                List<Point2> outline = Box(corner, spec.Columns.SizeMm, spec.Rows.SizeMm);
                if (spec.Mode == MaterialTestMode.Fill)
                {
                    pen.Fills.Add(new FillRegion([outline], EvenOdd: false));
                    shaded.Add(row, square, outline);
                }
                else
                {
                    pen.Cuts.Add(outline);
                }
            }
        }

        if (text.Count > 0)
        {
            PenWork pen = Pen("Text", "Line", spec.Text.SpeedMmPerSecond, spec.Text.Power, 1);
            pen.Cuts.AddRange(text.Select(stroke => stroke.Select(OnTable).Select(p => new Point2(Px(p.X), Px(p.Y))).ToList()));
            lines.Add(pen);
        }

        if (spec.Border.Enabled)
        {
            PenWork pen = Pen("Border", "Line", spec.Border.SpeedMmPerSecond, spec.Border.Power, 1);
            pen.Cuts.Add(Box(new Point2(left, top), width, depth));
            lines.Add(pen);
        }

        List<string> notes = Notes(spec, rows, columns, shown.Speed);
        string where = Where(bed, left, top, width, depth, shown.Distance);
        List<PenWork[]> parts = [.. pens.Concat(lines).Chunk(MercuryMachine.Pens)];
        List<PenWork[]> shadedParts = [.. shaded.Pens.Concat(lines).Chunk(MercuryMachine.Pens)];
        bool in3D = spec.Mode == MaterialTestMode.Fill && spec.Use3D && shadedParts.Count < parts.Count;
        if (in3D)
        {
            parts = shadedParts;
            notes.Add("These squares use 3D mode, so more of them fit in one job. Ordinary fills may burn a little darker at the same numbers.");
        }

        List<LaserJob> jobs = [];
        for (int i = 0; i < parts.Count; i++)
        {
            string name = $"MatTest{i + 1}of{parts.Count}";
            LaserJob job = in3D
                ? shaded.Write(used, name, parts[i], notes, shown, $"{where} {used.Dpi} DPI.")
                : JobBuilder.Build(used, name, parts[i], notes, allowMove: false, units: shown);
            jobs.Add(job with { WholeTest = new WorkBox(left, top, width, depth) });
        }

        return new MaterialTest(jobs, left, top, width, depth, where, notes);
    }

    /// <summary>How big the whole test is, wherever it is on the table. Throws when it is bigger than the table.</summary>
    public static (double WidthMm, double DepthMm) Size(LaserSettings settings, MaterialTestSpec spec, DisplayUnits? units = null)
    {
        BedInUse bed = JobBuilder.Bed(settings);
        MaterialTest middle = Build(settings, spec with { CenterXmm = bed.WidthMm / 2, CenterYmm = bed.DepthMm / 2 }, units);
        return (middle.WidthMm, middle.DepthMm);
    }

    /// <summary>
    /// The values along the rows or columns, lowest first, in even steps and rounded to what is
    /// written beside them, so the number burned is the number used.
    /// </summary>
    internal static IReadOnlyList<double> Values(MaterialTestAxis axis, SpeedUnit unit)
    {
        double Rounded(double value)
        {
            if (axis.Param != MaterialTestParam.Speed) return Math.Round(value, MidpointRounding.AwayFromZero);
            double shown = double.Parse((value * unit.PerMillimetrePerSecond).ToString(unit.Format, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            // Rounding in inches can step just past either end.
            return Math.Clamp(shown / unit.PerMillimetrePerSecond, MercuryMachine.SlowestSpeedMmPerSecond, MercuryMachine.TopSpeedMmPerSecond);
        }

        return Enumerable.Range(0, axis.Count)
            .Select(i => Rounded(axis.Count == 1 ? axis.Min : axis.Min + (axis.Max - axis.Min) * i / (axis.Count - 1))).ToList();
    }

    private static PenWork Pen(string name, string mode, double speed, double power, int passes) => new()
    {
        Name = name, Detail = mode, Power = power, Speed = MercuryMachine.SpeedPercent(speed), SpeedMmPerSecond = speed, Passes = passes,
    };

    /// <summary>
    /// The strokes of all the text, with the back left square's corner at 0, 0. Nothing goes behind
    /// the squares, because that is where the air takes the soot.
    /// </summary>
    private static List<List<Point2>> Text(MaterialTestSpec spec, IReadOnlyList<double> rows, IReadOnlyList<double> columns, SpeedUnit unit)
    {
        double columnPitch = spec.Columns.SizeMm + spec.GapMm, rowPitch = spec.Rows.SizeMm + spec.GapMm;
        double gridDepth = rows.Count * rowPitch - spec.GapMm, gridWidth = columns.Count * columnPitch - spec.GapMm;

        // Small enough that the numbers of neighbouring rows, and of columns when they stand on end, stay apart.
        double dot = Math.Min(BiggestDotMm, Math.Min(columnPitch, rowPitch) / (BlockFont.HeightDots + 1));
        double Span(string text) => (BlockFont.TextWidthDots(text) - 1) * dot;
        double height = (BlockFont.HeightDots - 1) * dot;

        List<List<Point2>> strokes = [];
        void Across(string text, double left, double top) => strokes.AddRange(BlockFont.Strokes(text).Select(s =>
            new List<Point2> { new(left + s.From.X * dot, top + s.From.Y * dot), new(left + s.To.X * dot, top + s.To.Y * dot) }));
        // Reads from the front to the back, with its top to the left.
        void OnEnd(string text, double left, double front) => strokes.AddRange(BlockFont.Strokes(text).Select(s =>
            new List<Point2> { new(left + s.From.Y * dot, front - s.From.X * dot), new(left + s.To.Y * dot, front - s.To.X * dot) }));

        List<string> rowNumbers = rows.Select(v => Written(v, spec.Rows.Param, unit)).ToList();
        for (int row = 0; row < rows.Count; row++)
            Across(rowNumbers[row], -TextGapMm - Span(rowNumbers[row]), (rows.Count - 1 - row) * rowPitch + (spec.Rows.SizeMm - height) / 2);
        string rowName = NameOf(spec.Rows.Param, unit);
        double nameLeft = -2 * TextGapMm - rowNumbers.Max(Span) - height;
        OnEnd(rowName, nameLeft, Math.Max(gridDepth, (gridDepth + Span(rowName)) / 2));

        List<string> columnNumbers = columns.Select(v => Written(v, spec.Columns.Param, unit)).ToList();
        double widest = columnNumbers.Max(Span), y = gridDepth + TextGapMm;
        bool onEnd = widest + 2 * dot > columnPitch;
        for (int column = 0; column < columns.Count; column++)
        {
            double middle = column * columnPitch + spec.Columns.SizeMm / 2;
            if (onEnd) OnEnd(columnNumbers[column], middle - height / 2, y + Span(columnNumbers[column]));
            else Across(columnNumbers[column], middle - Span(columnNumbers[column]) / 2, y);
        }

        y += (onEnd ? widest : height) + TextGapMm;
        string columnName = NameOf(spec.Columns.Param, unit);
        Across(columnName, Math.Max(0, (gridWidth - Span(columnName)) / 2), y);
        string title = spec.Title.Trim().ToUpperInvariant();
        if (title.Length > 0) Across(title, Math.Min(nameLeft + height + TextGapMm, 0), y + height + 2 * TextGapMm);
        return strokes;
    }

    private static string Written(double value, MaterialTestParam param, SpeedUnit unit) =>
        param == MaterialTestParam.Speed
            ? (value * unit.PerMillimetrePerSecond).ToString(unit.Format, CultureInfo.InvariantCulture)
            : value.ToString("0", CultureInfo.InvariantCulture);

    private static string NameOf(MaterialTestParam param, SpeedUnit unit) => param switch
    {
        MaterialTestParam.Speed => $"SPEED ({unit.Label.ToUpperInvariant()})",
        MaterialTestParam.Power => "POWER (%)",
        _ => "PASSES",
    };

    /// <summary>Says when neighbouring rows or columns come out the same.</summary>
    private static List<string> Notes(MaterialTestSpec spec, IReadOnlyList<double> rows, IReadOnlyList<double> columns, SpeedUnit unit)
    {
        List<string> notes = [];
        foreach ((string name, MaterialTestAxis axis, IReadOnlyList<double> values) in new[] { ("rows", spec.Rows, rows), ("columns", spec.Columns, columns) })
        {
            int different = values.Select(v => axis.Param == MaterialTestParam.Speed ? MercuryMachine.SteppedSpeed(v) : v).Distinct().Count();
            if (different == values.Count) continue;
            string step = axis.Param == MaterialTestParam.Speed ? unit.Write(MercuryMachine.SlowestSpeedMmPerSecond) : "1";
            notes.Add($"Some {name} will come out the same: {axis.Param.ToString().ToLowerInvariant()} changes in steps of {step}. " +
                      $"Use fewer {name}, or a wider range.");
        }

        IReadOnlyList<double> speeds = spec.Rows.Param == MaterialTestParam.Speed ? rows
            : spec.Columns.Param == MaterialTestParam.Speed ? columns : [spec.SpeedMmPerSecond];
        double slowest = MercuryMachine.TopSpeedMmPerSecond * SlowestFillPercent / 100;
        if (spec.Mode == MaterialTestMode.Fill && speeds.Any(speed => speed < slowest))
        {
            notes.Add($"The laser probably cannot fill slower than {unit.Write(slowest)}, so any slower squares will burn as if at that speed. " +
                      "Use Line to test slow cutting speeds.");
        }

        return notes;
    }

    /// <summary>The size, and the space the material has to cover, measured the way a person at the front of the laser would.</summary>
    private static string Where(BedInUse bed, double left, double top, double width, double depth, DistanceUnit unit)
    {
        double front = bed.DepthMm - top - depth;
        return $"Output size: {unit.Size(width, depth)}. The material must cover {unit.Number(left)} to {unit.Write(left + width)} from the left edge " +
               $"of the table, and {unit.Number(front)} to {unit.Write(front + depth)} from the front edge.";
    }

    private static void CheckOnBed(BedInUse bed, double left, double top, double width, double depth, DistanceUnit unit)
    {
        if (width > bed.WidthMm || depth > bed.DepthMm)
        {
            throw new InvalidOperationException($"The test is {unit.Size(width, depth)}, which is bigger than the {unit.Size(bed.WidthMm, bed.DepthMm)} table. " +
                                                "Use fewer or smaller squares.");
        }

        if (left >= 0 && top >= 0 && left + width <= bed.WidthMm && top + depth <= bed.DepthMm) return;
        throw new InvalidOperationException(
            $"The test would hang over the edge of the table. X Center must be from {Between(width, bed.WidthMm)}, and Y Center from {Between(depth, bed.DepthMm)}.");

        string Between(double size, double room) => $"{unit.Number(size / 2)} to {unit.Write(room - size / 2)}";
    }

    private static void Validate(MaterialTestSpec spec)
    {
        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static bool SpeedOk(double speed) => speed >= MercuryMachine.SlowestSpeedMmPerSecond && speed <= MercuryMachine.TopSpeedMmPerSecond;
        static bool PowerOk(double power) => power is >= 1 and <= 100;

        Require(spec.Rows.Param != spec.Columns.Param,
            $"The rows and the columns both change the {spec.Rows.Param.ToString().ToLowerInvariant()}. Pick something else for one of them.");
        foreach ((string name, MaterialTestAxis axis) in new[] { ("Rows", spec.Rows), ("Columns", spec.Columns) })
        {
            Require(axis.Count is >= 1 and <= MostRowsOrColumns, $"{name}: Count must be from 1 to {MostRowsOrColumns}.");
            Require(axis.Min <= axis.Max, $"{name}: Min is larger than Max.");
            Require(axis.SizeMm is >= SmallestSquareMm and <= BiggestSquareMm, $"{name}: the squares must be from {SmallestSquareMm} to {BiggestSquareMm} mm.");
            bool inRange = axis.Param switch
            {
                MaterialTestParam.Speed => SpeedOk(axis.Min) && SpeedOk(axis.Max),
                MaterialTestParam.Power => PowerOk(axis.Min) && PowerOk(axis.Max),
                _ => axis.Min >= 1 && axis.Max <= MostPasses,
            };
            Require(inRange, $"{name}: that {axis.Param.ToString().ToLowerInvariant()} is outside what the laser can do. " +
                             "Power goes from 1 to 100, because the laser still burns at 0.");
        }

        Require(spec.GapMm is >= SmallestGapMm and <= BiggestGapMm, $"The space between squares must be from {SmallestGapMm} to {BiggestGapMm} mm.");
        Require(SpeedOk(spec.SpeedMmPerSecond) && PowerOk(spec.Power) && spec.Passes is >= 1 and <= MostPasses,
            "The material setting is outside what the laser can do.");
        Require(!spec.Text.Enabled || (SpeedOk(spec.Text.SpeedMmPerSecond) && PowerOk(spec.Text.Power)), "The text setting is outside what the laser can do.");
        Require(!spec.Border.Enabled || (SpeedOk(spec.Border.SpeedMmPerSecond) && PowerOk(spec.Border.Power)), "The border setting is outside what the laser can do.");
        Require(MercuryMachine.DpiChoices.Contains(spec.FillDpi), $"The laser cannot engrave at {spec.FillDpi} DPI.");
        char? missing = spec.Title.ToUpperInvariant().Where(c => !BlockFont.Has(c)).Select(c => (char?)c).FirstOrDefault();
        Require(!spec.Text.Enabled || missing is null, $"The title cannot have \"{missing}\" in it. Use plain letters and numbers, and . , : / - + % ( ).");
    }
}
