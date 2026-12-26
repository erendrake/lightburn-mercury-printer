using System.Globalization;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Experiment 29: how many moves with the laser off it takes before new settings are safe.
/// One row for each number, with two boxes: faint, then the moves, then new settings, then dark.
/// Too few moves and the new settings reach the first box, so both come out dark.
/// </summary>
public static class ReadAheadExperiment
{
    private const double BoxMm = 6;
    private const double GapMm = 4;
    private const double RowMm = 9;
    private const double LabelMm = 10.5;
    private const double DotMm = 0.5;

    /// <summary>The labels have the last setting, and each row has one of its own before it.</summary>
    private const int LabelPen = MercuryMachine.Pens;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        29, ExperimentGroup.OnlyWhenChrisAsks, "How far ahead does the laser read?",
        "Each row: box A faint, N laser-off moves (JobWriter.Idle), a block of 16 pairs that makes this row's pen dark, box B with the same pen. " +
        "Boxes alike: the block reached box A, so N is too few. Clearly different: N is enough. A left box that is part faint and part dark counts as too few. " +
        "Firmware 2.28 holds up to 360 words, 5 to a move, so 72 moves should always do. The 10 squares caught on 2026-12-21 (27 version 1) come to about 60. " +
        "150 and 200 are there in case 1.42 reads further. 0 is the control: it must fail. If it passes, the experiment did not catch the read-ahead and the other rows prove nothing. " +
        "The rows run front to back, so 0 is first. Each row has its own pen, changed once, so a block can only spoil its own left box. " +
        "The labels are burned first, so the laser's queue is full before the first row. " +
        "If the smallest number that passes is N, use a good deal more than N in real jobs (D67, D73).",
        true,
        [
            new ExperimentParameter("moves", "Moves with the laser off, back row to front row. Keep a 0 last", ParameterUnit.Count, [200, 150, 100, 80, 60, 40, 20, 0], 0, 999, 3, MercuryMachine.Pens - 1),
            new ExperimentParameter("lowPower", "Power of the left boxes", ParameterUnit.Power, [10], 1, 100),
            new ExperimentParameter("highPower", "Power of the right boxes", ParameterUnit.Power, [90], 1, 100),
            new ExperimentParameter("speed", "Speed of the boxes", ParameterUnit.Speed, [10], 1, 90),
            new ExperimentParameter("labelPower", "Power of the numbers", ParameterUnit.Power, [40], 1, 100),
            new ExperimentParameter("labelSpeed", "Speed of the numbers", ParameterUnit.Speed, [15], 1, 90),
        ],
        [
            new ExperimentStep(
                "Two boxes beside each number",
                ChrisAsksText.Cardboard,
                [
                    ChrisAsksText.OnlyWhenAsked,
                    ChrisAsksText.Restart,
                    FillSettingsText.UntriedText,
                    "Put a piece of cardboard on the table at the front left.",
                ],
                [
                    "The numbers are burned first. Then each number gets two boxes, starting at the front with 0.",
                    "When it is done, look at the two boxes beside each number. Do they look the same, or is the left one much lighter?",
                    "It is fine if some pairs look the same. The 0 pair should. That is what this test is for.",
                    "Take a photo from straight above, with all the numbers in it, and send it to Chris.",
                ],
                Build,
                [ChrisAsksText.PanelError, ChrisAsksText.CardboardFire],
                "The highest number whose boxes are alike, and the lowest whose boxes differ, are the answer."),
        ]);

    private static LaserJob Build(ExperimentContext context)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        IReadOnlyList<double> moves = context.Values.List("moves");
        double low = context.Values.One("lowPower"), high = context.Values.One("highPower"), speed = context.Values.One("speed");
        double labelPower = context.Values.One("labelPower"), labelSpeed = context.Values.One("labelSpeed");
        if (low >= high) throw new InvalidOperationException("The left boxes must have less power than the right ones. Tell Chris.");

        double width = LabelMm + BoxMm + GapMm + BoxMm, depth = (moves.Count - 1) * RowMm + BoxMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(context, width, depth);
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, corner.X + width, corner.Y + depth);

        // Every row starts faint. A row's setting turns dark once, partway through that row, and stays dark.
        PenSetting faint = PenSetting.FromPercent(speed, low), dark = PenSetting.FromPercent(speed, high);
        PenSetting[] pens = [.. Enumerable.Repeat(faint, MercuryMachine.Pens - 1), PenSetting.FromPercent(labelSpeed, labelPower)];
        JobWriter writer = new(dpi, Self.Value.JobName(1, "Ahead"), [.. pens]);

        List<IReadOnlyList<Point2>> labels = [];
        for (int row = moves.Count - 1; row >= 0; row--)
        {
            Point2 at = new(corner.X, corner.Y + row * RowMm + (BoxMm - BlockFont.HeightDots * DotMm) / 2);
            foreach ((PixelPoint from, PixelPoint to) in BlockFont.Strokes(Text(moves[row])))
                labels.Add([new Point2(at.X + from.X * DotMm, at.Y + from.Y * DotMm), new Point2(at.X + to.X * DotMm, at.Y + to.Y * DotMm)]);
        }

        foreach (IReadOnlyList<Point2> stroke in labels) writer.CutPath(LabelPen, WriterJob.Pixels(stroke, dpi));

        List<PictureShape> shapes = [WriterJob.Lines(LabelPen, [.. labels])];
        List<PenSummary> summaries = [];
        for (int row = moves.Count - 1; row >= 0; row--)                // front row first
        {
            int pen = row + 1;
            double left = corner.X + LabelMm, top = corner.Y + row * RowMm;
            List<Point2> first = WriterJob.Square(left, top, BoxMm), second = WriterJob.Square(left + BoxMm + GapMm, top, BoxMm);
            writer.CutPath(pen, WriterJob.Pixels(first, dpi));
            writer.Idle((int)moves[row]);
            pens[pen - 1] = dark;
            writer.RedefinePens([.. pens]);
            writer.CutPath(pen, WriterJob.Pixels(second, dpi));
            shapes.Add(WriterJob.Lines(pen, first, second));
        }

        for (int row = 0; row < moves.Count; row++)
        {
            summaries.Add(new PenSummary(row + 1, $"Row {Text(moves[row])}", "Line", low, speed, 1,
                $"left box, {Text(moves[row])} moves, then right box at power {high:0.#}", null));
        }

        summaries.Add(new PenSummary(LabelPen, "Numbers", "Line", labelPower, labelSpeed, 1, $"line {labels.Count} path(s)", null));
        byte[] bytes = writer.Finish(WriterJob.ParkX(settings, corner.X + width, dpi));
        return WriterJob.Make(settings, bytes, summaries, shapes,
            $"{moves.Count} rows, a number and two {BoxMm:0.#} mm boxes in each. The back left corner is at {corner.X:0.#}, {corner.Y:0.#} mm from the laser's home corner.",
            ["New settings are sent partway through every row, which only experiments do."]);
    }

    private static string Text(double moves) => ((int)moves).ToString(CultureInfo.InvariantCulture);
}
