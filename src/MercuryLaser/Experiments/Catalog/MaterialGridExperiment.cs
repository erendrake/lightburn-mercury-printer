using System.Globalization;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Experiment 27: a labeled grid of every speed against every power, 81 squares at the
/// defaults. The laser holds 16 settings, so the filled grid gets its powers from 3D mode
/// levels (one pen per speed) and the outline grid sends all 16 settings again as it goes.
/// </summary>
public static class MaterialGridExperiment
{
    /// <summary>
    /// The pen power of the filled grid. At 100 a level means the same power whether the laser
    /// takes it as a power of its own or as a share of the pen's, which experiment 26 asks.
    /// </summary>
    private const int FullPower = 100;

    private const double DotMm = 0.5;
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
        "Step 2, outlines: ordinary line work, a new set of 16 settings each time the last is used up. Its labels are line strokes, because a job cannot engrave after line work. Run it only after experiment 19 version 2 came out faint then dark on both steps.",
        true,
        [
            new ExperimentParameter("powers", "Powers, left to right", ParameterUnit.Power, [10, 20, 30, 40, 50, 60, 70, 80, 90], 1, 100, 2, 10),
            new ExperimentParameter("speeds", "Speeds, front to back, in the order they burn", ParameterUnit.Speed, [90, 80, 70, 60, 50, 40, 30, 20, 10], 1, 100, 2, 10),
            new ExperimentParameter("squareMm", "Size of each square", ParameterUnit.Millimetres, [8], 6, 20),
            new ExperimentParameter("gapMm", "Space between squares", ParameterUnit.Millimetres, [3], 1, 10),
            new ExperimentParameter("labelPower", "Power of the labels", ParameterUnit.Power, [40], 1, 100),
            new ExperimentParameter("labelSpeed", "Speed of the labels", ParameterUnit.Speed, [50], 1, 90),
            new ExperimentParameter("lineLabelSpeed", "Speed of the labels in the outline step, where they are thin lines", ParameterUnit.Speed, [15], 1, 90),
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
                context => Build(context, 1),
                IfWrong,
                "3D mode. Does not need experiment 19."),
            new ExperimentStep(
                "Outlined squares",
                "A new flat piece of the same material, held down",
                SetUp(2),
                [
                    "The outlines are drawn first, one row at a time from the front to the back. The dirtiest row is at the back, so its soot blows away from the others. The labels come last.",
                    "Lines should get stronger evenly to the right and toward the back. If any square looks out of place, tell Chris which one.",
                    "Some squares may be burned right through. Write the name of the material on it, and send Chris a photo with the labels showing.",
                ],
                context => Build(context, 2),
                IfWrong,
                "Only after experiment 19 version 2 works."),
        ]);

    private static IReadOnlyList<string> SetUp(int step) =>
    [
        ChrisAsksText.OnlyWhenAsked,
        ChrisAsksText.Restart,
        FillSettingsText.UntriedText,
        "Put the material on the table at the front left.",
        ChrisAsksText.Number(step, "material"),
    ];

    private static LaserJob Build(ExperimentContext context, int step)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        IReadOnlyList<double> powers = context.Values.List("powers"), speeds = context.Values.List("speeds");
        double square = context.Values.One("squareMm"), pitch = square + context.Values.One("gapMm");
        PenSetting label = PenSetting.FromPercent(context.Values.One(step == 1 ? "labelSpeed" : "lineLabelSpeed"), context.Values.One("labelPower"));

        // Left to right: speed labels, squares. Back to front: squares, power labels, the two words.
        // Nothing is behind the slowest row, because that is where the air takes its soot.
        double gridWidth = powers.Count * pitch - context.Values.One("gapMm"), gridDepth = speeds.Count * pitch - context.Values.One("gapMm");
        double labelColumn = speeds.Max(s => TextWidthMm(Show(s))) + LabelGapMm;
        double line = LabelHeightMm + LabelGapMm;
        double width = Math.Max(labelColumn + gridWidth, TextWidthMm(SpeedWord + " " + PowerWord)), depth = gridDepth + 2 * line;
        Point2 corner = ExperimentLayout.FrontLeftMm(settings, width, depth);
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, corner.X + width, corner.Y + depth);
        double gridLeft = corner.X + labelColumn, gridTop = corner.Y;
        double RowTop(int row) => gridTop + (speeds.Count - 1 - row) * pitch;      // the first speed is the front row

        List<GridLabel> labels =
        [
            new(SpeedWord, corner.X, gridTop + gridDepth + LabelGapMm + line),
            new(PowerWord, corner.X + width - TextWidthMm(PowerWord), gridTop + gridDepth + LabelGapMm + line),
        ];
        for (int row = 0; row < speeds.Count; row++)
        {
            string text = Show(speeds[row]);
            labels.Add(new GridLabel(text, gridLeft - LabelGapMm - TextWidthMm(text), RowTop(row) + (square - LabelHeightMm) / 2));
        }

        for (int column = 0; column < powers.Count; column++)
        {
            string text = Show(powers[column]);
            labels.Add(new GridLabel(text, gridLeft + column * pitch + (square - TextWidthMm(text)) / 2, gridTop + gridDepth + LabelGapMm));
        }

        List<Point2> dots = labels.SelectMany(l => BlockFont.Dots(l.Text).Select(d => l.At(d, 0))).ToList();
        List<IReadOnlyList<Point2>> strokes = labels
            .SelectMany(l => BlockFont.Strokes(l.Text).Select(s => (IReadOnlyList<Point2>)[l.At(s.From, 0.5), l.At(s.To, 0.5)])).ToList();

        byte[] bytes = step == 1
            ? FilledJob(settings, label, dots, powers, speeds, gridLeft, RowTop, square, pitch, corner.X + width)
            : OutlineJob(settings, label, strokes, powers, speeds, gridLeft, RowTop, square, pitch, corner.X + width);

        List<PenSummary> summaries = [];
        List<PictureShape> shapes = [];
        for (int row = 0; row < speeds.Count; row++)
        {
            int number = row + 1;
            summaries.Add(new PenSummary(number, $"Row {row + 1}", step == 1 ? "Fill" : "Line", powers.Max(), speeds[row], 1,
                $"{powers.Count} squares, power {string.Join(" ", powers.Select(Show))}", null));
            List<IReadOnlyList<Point2>> boxes = [];
            for (int column = 0; column < powers.Count; column++) boxes.Add(WriterJob.Square(gridLeft + column * pitch, RowTop(row), square));
            shapes.Add(new PictureShape(number, null, Filled: step == 1, EvenOdd: false, boxes));
        }

        int last = speeds.Count + 1;
        summaries.Add(new PenSummary(last, "Labels", step == 1 ? "Fill" : "Line", label.PowerPercent, label.SpeedTenths / 10.0, 1, "the labels, last", null));
        shapes.Add(step == 1
            ? new PictureShape(last, null, Filled: true, EvenOdd: false, dots.Select(d => (IReadOnlyList<Point2>)WriterJob.Square(d.X, d.Y, DotMm)).ToList())
            : new PictureShape(last, null, Filled: false, EvenOdd: false, strokes));
        return WriterJob.Make(settings, bytes, summaries, shapes,
            $"Grid of {powers.Count} x {speeds.Count} squares with labels, {width:0.#} x {depth:0.#} mm, top-left corner at {corner.X:0.#}, {corner.Y:0.#} mm from the laser's home corner. {dpi} DPI.",
            [step == 1
                ? "This job is in 3D mode: the power of each square is a gray level, not a setting."
                : "The numbers in the first column are rows, not the laser's settings: all 16 settings are sent again partway through."]);
    }

    /// <summary>One pen per speed, all at full power; the power of a square is its gray level. Then the labels.</summary>
    private static byte[] FilledJob(LaserSettings settings, PenSetting label, List<Point2> dots, IReadOnlyList<double> powers, IReadOnlyList<double> speeds,
                                    double gridLeft, Func<int, double> rowTopMm, double square, double pitch, double rightMm)
    {
        int dpi = settings.Dpi;
        List<PenSetting> pens = [.. speeds.Select(s => PenSetting.FromPercent(s, FullPower)), label with { PowerPercent = FullPower }];
        JobWriter writer = new(dpi, Self.Value.JobName(1, "Fills"), pens);
        for (int row = 0; row < speeds.Count; row++)
        {
            int rowLeft = WriterJob.Px(gridLeft, dpi), rowTop = WriterJob.Px(rowTopMm(row), dpi);
            int rowRight = WriterJob.Px(gridLeft + (powers.Count - 1) * pitch + square, dpi);
            GrayBitmap squares = new(rowRight - rowLeft, WriterJob.Px(rowTopMm(row) + square, dpi) - rowTop);
            for (int column = 0; column < powers.Count; column++)
            {
                double x = gridLeft + column * pitch;
                squares.Fill(WriterJob.Px(x, dpi) - rowLeft, 0, WriterJob.Px(x + square, dpi) - rowLeft, squares.Height,
                    (byte)MercuryMachine.GrayTop((int)Math.Round(powers[column])));
            }

            writer.EngraveGray(row + 1, rowLeft, rowTop, squares);
        }

        (int left, int top, MonoBitmap text) = Labels(dots, dpi);
        GrayBitmap shaded = new(text.Width, text.Height);
        shaded.DeepenWhereSet(text, (byte)MercuryMachine.GrayTop(label.PowerPercent));
        writer.EngraveGray(pens.Count, left, top, shaded);
        return writer.Finish(WriterJob.ParkX(settings, rightMm, dpi));
    }

    /// <summary>
    /// An outline per square, then the labels, all line work: the job format has no engraving
    /// after lines. The header holds the first 16 squares' settings; after that all 16 are sent
    /// again for the next 16. The last set also holds the labels' setting and is filled up with
    /// <see cref="PenSetting.Unused"/>.
    /// </summary>
    private static byte[] OutlineJob(LaserSettings settings, PenSetting label, List<IReadOnlyList<Point2>> strokes, IReadOnlyList<double> powers, IReadOnlyList<double> speeds,
                                     double gridLeft, Func<int, double> rowTopMm, double square, double pitch, double rightMm)
    {
        int dpi = settings.Dpi;
        List<PenSetting> all = [.. speeds.SelectMany(s => powers.Select(p => PenSetting.FromPercent(s, p))), label];
        JobWriter writer = new(dpi, Self.Value.JobName(2, "Outlines"), all.Take(MercuryMachine.Pens).ToList());
        for (int i = 0; i < all.Count; i++)
        {
            if (i > 0 && i % MercuryMachine.Pens == 0)
            {
                List<PenSetting> next = all.Skip(i).Take(MercuryMachine.Pens).ToList();
                next.AddRange(Enumerable.Repeat(PenSetting.Unused, MercuryMachine.Pens - next.Count));
                writer.RedefinePens(next);
            }

            int pen = i % MercuryMachine.Pens + 1;
            if (i == all.Count - 1)
            {
                foreach (IReadOnlyList<Point2> stroke in strokes) writer.CutPath(pen, WriterJob.Pixels(stroke, dpi));
                break;
            }

            int row = i / powers.Count, column = i % powers.Count;
            writer.CutPath(pen, WriterJob.Pixels(WriterJob.Square(gridLeft + column * pitch, rowTopMm(row), square), dpi));
        }

        return writer.Finish(WriterJob.ParkX(settings, rightMm, dpi));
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

    /// <summary>One label and where its top-left corner goes, in millimetres.</summary>
    private sealed record GridLabel(string Text, double LeftMm, double TopMm)
    {
        /// <summary>A dot's corner on the table (<paramref name="into"/> 0) or its middle (0.5).</summary>
        public Point2 At(PixelPoint dot, double into) => new(LeftMm + (dot.X + into) * DotMm, TopMm + (dot.Y + into) * DotMm);
    }
}
