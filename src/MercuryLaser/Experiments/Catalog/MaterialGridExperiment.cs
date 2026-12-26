using System.Globalization;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Experiment 27: a labeled grid of every speed against every power, 81 squares at the
/// defaults. The laser holds 16 settings, so the filled grid gets its powers from 3D mode
/// levels (one pen per speed) and the outline grid is split into jobs of at most 16 settings.
/// The last step is a short outline grid of its own, down to speeds that cut.
/// </summary>
public static class MaterialGridExperiment
{
    /// <summary>
    /// The pen power of the filled grid. At 100 a level means the same power whether the laser
    /// takes it as a power of its own or as a share of the pen's, which experiment 26 asks.
    /// </summary>
    private const int FullPower = 100;

    /// <summary>How many jobs the outlines are split into: enough for 81 squares and the labels.</summary>
    public const int OutlineParts = 6;

    /// <summary>The number of the last step, the slow lines: after the fills and the outline parts.</summary>
    public const int SlowLinesStep = OutlineParts + 2;

    private const double DotMm = 0.4;
    private const double LabelGapMm = 2;
    private const double LabelHeightMm = BlockFont.HeightDots * DotMm;
    private const string PowerWord = "POWER %";
    private const string SpeedWord = "SPEED %";
    private static readonly Lazy<Experiment> Self = new(Create);

    private static readonly IReadOnlyList<string> IfWrong =
    [
        ChrisAsksText.PanelError,
        "Some squares are strong on purpose. If the material keeps burning after the laser has moved on, press Stop on the laser and tell Chris.",
    ];

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        27, ExperimentGroup.OnlyWhenChrisAsks, "Material test: every speed and power",
        "A 9 x 9 grid, 10 to 90 percent each way. Power rises to the right. The fastest speed is at the front and burns first; the slowest is at the back and burns last. " +
        "The laser's air runs from front to back, so soot from the slow, strong squares blows away from the clean ones. The labels are at the front and left, in one built-in font, and are written last. " +
        "Experiments are capped at speed 90; for a 10 x 10 grid up to 100, set limits.maxSpeed to 100 and give both lists ten values. " +
        "Step 1, filled squares: one 3D mode job, one pen per speed at power 100, the power of each square from its gray level (power x 199 + 50) / 100. " +
        "At pen power 100 that reads the same whether levels are absolute or a share. It assumes the scale is even and that a level burns like the same power in an ordinary fill: experiment 26 checks both. " +
        "Steps 2 to 7, outlines: ordinary line work, six jobs of up to 16 squares on one piece, each with its settings sent once at the start. " +
        "Version 3 is version 2 with smaller squares. Version 1 drew them in one job that sent 16 new settings five times; on 2026-12-21 the squares from the 7th of each set on seem to have burned with the next set's settings, so its outline grid is not to be trusted. " +
        "The labels are line strokes, because a job cannot engrave after line work, and come at the end of the last job. " +
        "Six jobs hold 95 squares and the labels: a 10 x 10 grid works for the fills only. " +
        "Step 8, slow lines: one job on its own piece. On 2026-12-22 the outlines came out darker at speed 90 than at 10, and nothing cut. " +
        "This one goes on down to speed 1, on boxes 20 mm wide so the head has room to get up to speed on the front and back lines, and 10 mm deep to save material. Judge the front and back lines: at 10 mm, speeds 90 and 10 hardly differ. Speeds 90 and 10 are both at the front and at the back: " +
        "if the two rows of a speed match, the place on the table does not matter, and the difference between 90 and 10 is the speed itself. " +
        "The slow squares should cut through, so be with dad for it, as for experiment 9.",
        true,
        [
            new ExperimentParameter("powers", "Powers, left to right", ParameterUnit.Power, [10, 20, 30, 40, 50, 60, 70, 80, 90], 1, 100, 2, 10),
            new ExperimentParameter("speeds", "Speeds, front to back, in the order they burn", ParameterUnit.Speed, [90, 80, 70, 60, 50, 40, 30, 20, 10], 1, 100, 2, 10),
            new ExperimentParameter("squareMm", "Size of each square", ParameterUnit.Millimetres, [5], 5, 20),
            new ExperimentParameter("gapMm", "Space between squares", ParameterUnit.Millimetres, [2], 1, 10),
            new ExperimentParameter("labelPower", "Power of the labels", ParameterUnit.Power, [40], 1, 100),
            new ExperimentParameter("labelSpeed", "Speed of the labels", ParameterUnit.Speed, [50], 1, 90),
            new ExperimentParameter("lineLabelSpeed", "Speed of the labels in the outline step, where they are thin lines", ParameterUnit.Speed, [15], 1, 90),
            new ExperimentParameter("slowPowers", "Slow lines step: powers, left to right", ParameterUnit.Power, [40, 100], 1, 100, 1, 7),
            new ExperimentParameter("slowSpeeds", "Slow lines step: speeds, front to back, in the order they burn", ParameterUnit.Speed, [90, 10, 5, 3, 1, 10, 90], 0.5, 90, 2, 15),
            new ExperimentParameter("slowSquareMm", "Slow lines step: width of each box. It is half as deep", ParameterUnit.Millimetres, [20], 6, 40),
        ],
        [
            new ExperimentStep(
                "Filled squares",
                "A flat piece of the material you want to test, held down",
                SetUp(1),
                [
                    "The squares are filled in first, one row at a time from the front to the back. The dirtiest row is at the back, so its soot blows away from the others. The labels come last.",
                    "The numbers along the front are power. The numbers on the left are speed. Squares get stronger to the right and toward the back.",
                    "Write the name of the material on it, and send Chris a photo with the labels showing.",
                ],
                BuildFills,
                IfWrong,
                "3D mode. Does not need experiment 19."),
            .. Enumerable.Range(1, OutlineParts).Select(OutlineStep),
            new ExperimentStep(
                "Slow lines",
                "A new flat piece of the same material, held down",
                [
                    ChrisAsksText.OnlyWhenAsked,
                    CuttingThroughExperiment.SafetyLine,
                    ChrisAsksText.Restart,
                    "Put the material on the table at the front left, with room under it so a piece can drop out.",
                    ChrisAsksText.Number(SlowLinesStep, "material"),
                ],
                [
                    "Two columns of boxes are drawn, from the front to the back. Some rows are slow and may cut right through. The labels come last.",
                    "Speeds 10 and 90 are there twice, at the front and at the back. That is on purpose.",
                    "When it is done, lift the material gently. Tell Chris which boxes fell out, by the numbers beside and below them. For 10 and 90, say whether it was the front row or the back row.",
                    "Write the name of the material on it, and send Chris a photo with the labels showing.",
                ],
                BuildSlowLines,
                [ChrisAsksText.PanelError, "If the material catches fire, press Stop on the laser. " + CuttingThroughExperiment.FireResponse],
                "One job, settings sent once. Needs the wording of FireResponse, as experiment 9 does."),
        ])
    {
        Version = 3,
    };

    private static ExperimentStep OutlineStep(int part)
    {
        bool first = part == 1, last = part == OutlineParts;
        return new ExperimentStep(
            $"Outlined squares, part {part} of {OutlineParts}",
            first ? "A new flat piece of the same material, held down" : "The same piece of material, not moved",
            first ? SetUp(2) : ["Leave the material exactly where it is. Each part carries on where the last one stopped."],
            last
                ?
                [
                    "The last outlines are drawn, then the labels.",
                    "Lines should get stronger evenly to the right and toward the back. If any square looks out of place, tell Chris which one.",
                    "Some squares may be burned right through. Write the name of the material on it, and send Chris a photo with the labels showing.",
                ]
                : ["Some outlines are drawn, from the front toward the back. A row may stop partway: the next part finishes it.", "Leave the material where it is and go to the next step."],
            context => BuildOutlines(context, part),
            [.. IfWrong, "If the material moves before the last part is done, stop and tell Chris. The rest would land in the wrong place."],
            "Up to 16 settings, sent once.")
        { SamePiece = !first };
    }

    private static IReadOnlyList<string> SetUp(int step) =>
    [
        ChrisAsksText.OnlyWhenAsked,
        ChrisAsksText.Restart,
        FillSettingsText.UntriedText,
        "Put the material on the table at the front left.",
        ChrisAsksText.Number(step, "material"),
    ];

    private static LaserJob BuildFills(ExperimentContext context)
    {
        LaserSettings settings = context.Settings;
        GridLayout grid = Layout(context);
        IReadOnlyList<double> powers = grid.Powers, speeds = grid.Speeds;
        PenSetting label = PenSetting.FromPercent(context.Values.One("labelSpeed"), context.Values.One("labelPower"));
        List<Point2> dots = grid.Labels.SelectMany(l => BlockFont.Dots(l.Text).Select(d => l.At(d, 0))).ToList();
        byte[] bytes = FilledJob(settings, label, dots, grid);

        List<PenSummary> summaries = [];
        List<PictureShape> shapes = [];
        for (int row = 0; row < speeds.Count; row++)
        {
            int pen = row + 1;
            summaries.Add(new PenSummary(pen, $"Row {pen}", "Fill", powers.Max(), speeds[row], 1,
                $"{powers.Count} squares, power {string.Join(" ", powers.Select(Show))}", null));
            shapes.Add(new PictureShape(pen, null, Filled: true, EvenOdd: false,
                Enumerable.Range(0, powers.Count).Select(column => (IReadOnlyList<Point2>)grid.Square(row, column)).ToList()));
        }

        int last = speeds.Count + 1;
        summaries.Add(new PenSummary(last, "Labels", "Fill", label.PowerPercent, label.SpeedTenths / 10.0, 1, "the labels, last", null));
        shapes.Add(new PictureShape(last, null, Filled: true, EvenOdd: false,
            dots.Select(d => (IReadOnlyList<Point2>)WriterJob.Square(d.X, d.Y, DotMm)).ToList()));
        return WriterJob.Make(settings, bytes, summaries, shapes, grid.Placement(settings.Dpi),
            ["This job is in 3D mode: the power of each square is a gray level, not a setting."]);
    }

    /// <summary>
    /// One part of the outline grid: the next 16 squares, front row first, each with a setting of
    /// its own. The labels are the last piece of work of all, so they end the last part.
    /// </summary>
    private static LaserJob BuildOutlines(ExperimentContext context, int part)
    {
        GridLayout grid = Layout(context);
        int columns = grid.Powers.Count, squares = columns * grid.Speeds.Count;
        if (squares + 1 > OutlineParts * MercuryMachine.Pens)
            throw new InvalidOperationException($"The outlines hold at most {OutlineParts * MercuryMachine.Pens - 1} squares, and these numbers ask for {squares}. Tell Chris.");

        int start = (part - 1) * MercuryMachine.Pens;
        if (start > squares)
            throw new InvalidOperationException("There is nothing left to draw in this part with these numbers. The outlines are finished.");

        LaserJob job = OutlineJob(context, grid, start, Self.Value.JobName(part + 1, "Outlines"), $"Part {part} of {OutlineParts}. ");
        return job with { WholeTest = new WorkBox(grid.LeftMm, grid.TopMm, grid.WidthMm, grid.DepthMm) };
    }

    /// <summary>The slow lines: a small outline grid that is one job, labels and all.</summary>
    private static LaserJob BuildSlowLines(ExperimentContext context)
    {
        GridLayout grid = Layout(context, "slowPowers", "slowSpeeds", "slowSquareMm", depthShare: 0.5);
        int squares = grid.Powers.Count * grid.Speeds.Count;
        if (squares >= MercuryMachine.Pens)
            throw new InvalidOperationException($"The slow lines hold at most {MercuryMachine.Pens - 1} squares, and these numbers ask for {squares}. Tell Chris.");
        return OutlineJob(context, grid, 0, Self.Value.JobName(SlowLinesStep, "SlowLines"), "");
    }

    /// <summary>
    /// One job of outlines: up to 16 squares of <paramref name="grid"/> from number <paramref name="start"/> on,
    /// each with a setting of its own, and the labels when there is a setting left for them.
    /// </summary>
    private static LaserJob OutlineJob(ExperimentContext context, GridLayout grid, int start, string jobName, string placementPrefix)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        int columns = grid.Powers.Count, squares = columns * grid.Speeds.Count;
        List<PenSetting> pens = [];
        List<IReadOnlyList<IReadOnlyList<Point2>>> work = [];
        List<PenSummary> summaries = [];
        for (int i = start; i < Math.Min(start + MercuryMachine.Pens, squares); i++)
        {
            double speed = grid.Speeds[i / columns], power = grid.Powers[i % columns];
            pens.Add(PenSetting.FromPercent(speed, power));
            work.Add([grid.Square(i / columns, i % columns)]);
            summaries.Add(new PenSummary(pens.Count, $"Square {i + 1}", "Line", power, speed, 1, "one outline", null));
        }

        if (start + MercuryMachine.Pens > squares)
        {
            PenSetting label = PenSetting.FromPercent(context.Values.One("lineLabelSpeed"), context.Values.One("labelPower"));
            pens.Add(label);
            work.Add(grid.Labels.SelectMany(l => BlockFont.Strokes(l.Text)
                .Select(s => (IReadOnlyList<Point2>)[l.At(s.From, 0.5), l.At(s.To, 0.5)])).ToList());
            summaries.Add(new PenSummary(pens.Count, "Labels", "Line", label.PowerPercent, label.SpeedTenths / 10.0, 1, "the labels, last", null));
        }

        JobWriter writer = new(dpi, jobName, pens);
        for (int i = 0; i < work.Count; i++)
        {
            foreach (IReadOnlyList<Point2> path in work[i]) writer.CutPath(i + 1, WriterJob.Pixels(path, dpi));
        }

        byte[] bytes = writer.Finish(WriterJob.ParkX(settings, grid.RightMm, dpi));
        return WriterJob.Make(settings, bytes, summaries,
            work.Select((paths, i) => new PictureShape(i + 1, null, Filled: false, EvenOdd: false, paths)).ToList(),
            placementPrefix + grid.Placement(dpi), []);
    }

    /// <summary>
    /// Where everything goes, the same for every job of a grid. Left to right: speed labels, squares. Back
    /// to front: squares, power labels, the two words. Nothing is behind the slowest row, because
    /// that is where the air takes its soot.
    /// </summary>
    private static GridLayout Layout(ExperimentContext context, string powersName = "powers", string speedsName = "speeds", string squareName = "squareMm", double depthShare = 1)
    {
        LaserSettings settings = context.Settings;
        IReadOnlyList<double> powers = context.Values.List(powersName), speeds = context.Values.List(speedsName);
        double square = context.Values.One(squareName), boxDepth = square * depthShare;
        double gap = context.Values.One("gapMm"), pitch = square + gap, rowPitch = boxDepth + gap;
        double gridWidth = powers.Count * pitch - gap, gridDepth = speeds.Count * rowPitch - gap;
        double labelColumn = speeds.Max(s => TextWidthMm(Show(s))) + LabelGapMm;
        double line = LabelHeightMm + LabelGapMm;
        double width = Math.Max(labelColumn + gridWidth, TextWidthMm(SpeedWord + " " + PowerWord)), depth = gridDepth + 2 * line;
        Point2 corner = ExperimentLayout.FrontLeftMm(context, width, depth);
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, corner.X + width, corner.Y + depth);
        double gridLeft = corner.X + labelColumn, top = corner.Y;

        List<GridLabel> labels =
        [
            new(SpeedWord, corner.X, top + gridDepth + LabelGapMm + line),
            new(PowerWord, corner.X + width - TextWidthMm(PowerWord), top + gridDepth + LabelGapMm + line),
        ];
        GridLayout grid = new(powers, speeds, square, boxDepth, pitch, rowPitch, corner.X, gridLeft, top, width, depth, labels);
        for (int row = 0; row < speeds.Count; row++)
        {
            string text = Show(speeds[row]);
            labels.Add(new GridLabel(text, gridLeft - LabelGapMm - TextWidthMm(text), grid.RowTop(row) + (boxDepth - LabelHeightMm) / 2));
        }

        for (int column = 0; column < powers.Count; column++)
        {
            string text = Show(powers[column]);
            labels.Add(new GridLabel(text, grid.ColumnLeft(column) + (square - TextWidthMm(text)) / 2, top + gridDepth + LabelGapMm));
        }

        return grid;
    }

    /// <summary>One pen per speed, all at full power; the power of a square is its gray level. Then the labels.</summary>
    private static byte[] FilledJob(LaserSettings settings, PenSetting label, List<Point2> dots, GridLayout grid)
    {
        int dpi = settings.Dpi;
        int lastColumn = grid.Powers.Count - 1;
        List<PenSetting> pens = [.. grid.Speeds.Select(s => PenSetting.FromPercent(s, FullPower)), label with { PowerPercent = FullPower }];
        JobWriter writer = new(dpi, Self.Value.JobName(1, "Fills"), pens);
        for (int row = 0; row < grid.Speeds.Count; row++)
        {
            int rowLeft = WriterJob.Px(grid.ColumnLeft(0), dpi), rowTop = WriterJob.Px(grid.RowTop(row), dpi);
            int rowRight = WriterJob.Px(grid.ColumnLeft(lastColumn) + grid.SquareMm, dpi);
            GrayBitmap squares = new(rowRight - rowLeft, WriterJob.Px(grid.RowTop(row) + grid.BoxDepthMm, dpi) - rowTop);
            for (int column = 0; column <= lastColumn; column++)
            {
                double x = grid.ColumnLeft(column);
                squares.Fill(WriterJob.Px(x, dpi) - rowLeft, 0, WriterJob.Px(x + grid.SquareMm, dpi) - rowLeft, squares.Height,
                    (byte)MercuryMachine.GrayTop((int)Math.Round(grid.Powers[column])));
            }

            writer.EngraveGray(row + 1, rowLeft, rowTop, squares);
        }

        (int left, int top, MonoBitmap text) = Labels(dots, dpi);
        GrayBitmap shaded = new(text.Width, text.Height);
        shaded.DeepenWhereSet(text, (byte)MercuryMachine.GrayTop(label.PowerPercent));
        writer.EngraveGray(pens.Count, left, top, shaded);
        return writer.Finish(WriterJob.ParkX(settings, grid.RightMm, dpi));
    }

    /// <summary>The label dots as one picture, and where its top-left corner goes.</summary>
    private static (int Left, int Top, MonoBitmap Text) Labels(List<Point2> dots, int dpi)
    {
        int left = WriterJob.Px(dots.Min(d => d.X), dpi), top = WriterJob.Px(dots.Min(d => d.Y), dpi);
        MonoBitmap text = new(WriterJob.Px(dots.Max(d => d.X) + DotMm, dpi) - left, WriterJob.Px(dots.Max(d => d.Y) + DotMm, dpi) - top);
        foreach (Point2 dot in dots)
        {
            for (int y = WriterJob.Px(dot.Y, dpi); y < WriterJob.Px(dot.Y + DotMm, dpi); y++)
            {
                for (int x = WriterJob.Px(dot.X, dpi); x < WriterJob.Px(dot.X + DotMm, dpi); x++) text.Set(x - left, y - top);
            }
        }

        return (left, top, text);
    }

    private static double TextWidthMm(string text) => BlockFont.TextWidthDots(text) * DotMm;

    private static string Show(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>The whole grid on the table, in millimetres. The first speed is the front row.</summary>
    private sealed record GridLayout(
        IReadOnlyList<double> Powers, IReadOnlyList<double> Speeds, double SquareMm, double BoxDepthMm, double PitchMm, double RowPitchMm,
        double LeftMm, double GridLeftMm, double TopMm, double WidthMm, double DepthMm, IReadOnlyList<GridLabel> Labels)
    {
        public double RightMm => LeftMm + WidthMm;

        public double ColumnLeft(int column) => GridLeftMm + column * PitchMm;

        public double RowTop(int row) => TopMm + (Speeds.Count - 1 - row) * RowPitchMm;

        public List<Point2> Square(int row, int column) => WriterJob.Rectangle(ColumnLeft(column), RowTop(row), SquareMm, BoxDepthMm);

        public string Placement(int dpi) =>
            $"Grid of {Powers.Count} x {Speeds.Count} squares with labels, {WidthMm:0.#} x {DepthMm:0.#} mm, " +
            $"top-left corner at {LeftMm:0.#}, {TopMm:0.#} mm from the laser's home corner. {dpi} DPI.";
    }

    /// <summary>One label and where its top-left corner goes, in millimetres.</summary>
    private sealed record GridLabel(string Text, double LeftMm, double TopMm)
    {
        /// <summary>A dot's corner on the table (<paramref name="into"/> 0) or its middle (0.5).</summary>
        public Point2 At(PixelPoint dot, double into) => new(LeftMm + (dot.X + into) * DotMm, TopMm + (dot.Y + into) * DotMm);
    }
}
