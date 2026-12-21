using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Experiment 26: a row of 3D mode squares, then a row of ordinary filled squares at known
/// powers behind it on the same wood, to see what power a 3D level really gives.
/// </summary>
public static class GrayMatchExperiment
{
    private const double SquareMm = 10;
    private const double RowDepthMm = 15;
    private const double GapMm = 5;
    private const int MaxSquares = 8;

    /// <summary>A piece that holds both rows at any number of squares: the first job alone would ask for too little.</summary>
    private static readonly string Size = MaterialSize.Sentence(
        ExperimentLayout.LeftMm + MaxSquares * SquareMm, ExperimentLayout.FrontMarginMm + 2 * RowDepthMm + GapMm,
        MercuryMachine.TableXmm, MercuryMachine.TableYmm);

    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        26, ExperimentGroup.OnlyWhenChrisAsks, "Matching shades to ordinary squares",
        "Follows experiment 23 (retired, 3D mode works): is a 3D level a power of its own, or a share of the pen's power? " +
        "Step 1 (front row): one 3D job, one pen at the highest of the powers, each square at the driver's level for its power, (power x 199 + 50) / 100. " +
        "Step 2 (back row, burned last because the air blows soot from front to back): ordinary fills, one pen per power, same speed, same wood. Two jobs, because a job is either 3D or not. " +
        "Each front square like the one behind it: a level is a power of its own (level / 199). " +
        "Each front square clearly weaker, with the 20 in front looking like the 10 behind and the 40 like the 20: the level is a share of the pen's power (at a pen power of 50). " +
        "Compare depth as well as color: on pine the colors were nearly the same from band 3 up.",
        true,
        [
            new ExperimentParameter("powers", "Power of each square, left to right", ParameterUnit.Power, [10, 20, 30, 40, 50], 1, 100, 2, MaxSquares),
            new ExperimentParameter("speed", "Speed of every square", ParameterUnit.Speed, [20], 1, 90),
        ],
        [
            new ExperimentStep(
                "The front row, in shades",
                FillSettingsText.Wood + ". " + Size,
                [
                    ChrisAsksText.OnlyWhenAsked,
                    ChrisAsksText.Restart,
                    "Put the wood on the table at the front left, flat and held down. It must stay exactly where it is for both steps.",
                ],
                ["A row of squares is filled in, side by side with no gaps, stronger toward the right.", "Leave the wood where it is and go to the next step."],
                context => Build(context, 1),
                [ChrisAsksText.PanelError, .. FillSettingsText.IfFire],
                "3D mode, one pen.") { MaterialGivesSize = true },
            new ExperimentStep(
                "The back row, ordinary squares",
                "The same piece of wood, not moved. " + Size,
                ["Leave the wood exactly where it is."],
                [
                    "A second row of squares is filled in, behind the first.",
                    "Look at both rows and run a finger over them. For each square in the front row, tell Chris which square in the back row it is most like, counting from the left.",
                ],
                context => Build(context, 2),
                [ChrisAsksText.PanelError, .. FillSettingsText.IfFire],
                "Ordinary fill, one pen per power.") { MaterialGivesSize = true },
        ]);

    private static LaserJob Build(ExperimentContext context, int step)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        double speed = context.Values.One("speed");
        List<PenSetting> plain = context.Values.List("powers").Select(p => PenSetting.FromPercent(speed, p)).ToList();
        int highest = plain.Max(p => p.PowerPercent);
        double widthMm = plain.Count * SquareMm;

        // Both steps place the whole test, so the two rows line up whatever the numbers are.
        Point2 corner = ExperimentLayout.FrontLeftMm(settings, widthMm, 2 * RowDepthMm + GapMm);
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, corner.X + widthMm, corner.Y + 2 * RowDepthMm + GapMm);
        double topMm = step == 2 ? corner.Y : corner.Y + RowDepthMm + GapMm;
        int left = WriterJob.Px(corner.X, dpi), top = WriterJob.Px(topMm, dpi);
        int width = WriterJob.Px(corner.X + widthMm, dpi) - left, height = WriterJob.Px(topMm + RowDepthMm, dpi) - top;

        List<PenSetting> pens = step == 1 ? [PenSetting.FromPercent(speed, highest)] : plain;
        JobWriter writer = new(dpi, Self.Value.JobName(step, step == 1 ? "Shades" : "Plain"), pens);
        GrayBitmap shades = new(width, height);
        List<PictureShape> shapes = [];
        for (int i = 0; i < plain.Count; i++)
        {
            double squareLeftMm = corner.X + i * SquareMm;
            int from = WriterJob.Px(squareLeftMm, dpi) - left, to = WriterJob.Px(squareLeftMm + SquareMm, dpi) - left;
            int pen = step == 1 ? 1 : i + 1;
            if (step == 1) shades.Fill(from, 0, to, height, (byte)MercuryMachine.GrayTop(plain[i].PowerPercent));
            else writer.FillRect(pen, left + from, top, to - from, height);
            shapes.Add(WriterJob.FilledBox(pen, squareLeftMm, topMm, SquareMm, RowDepthMm));
        }

        if (step == 1) writer.EngraveGray(1, left, top, shades);
        byte[] bytes = writer.Finish(WriterJob.ParkX(settings, corner.X + widthMm, dpi));

        string size = $"engrave {widthMm:0.#} x {RowDepthMm:0.#} mm";
        List<PenSummary> summaries = step == 1
            ? [new PenSummary(1, "Shades", "Fill", highest, speed, 1, $"{size}, levels {string.Join(", ", plain.Select(p => MercuryMachine.GrayTop(p.PowerPercent)))}", null)]
            : plain.Select((p, i) => new PenSummary(i + 1, $"Square {i + 1}", "Fill", p.PowerPercent, speed, 1, $"engrave {SquareMm:0.#} x {RowDepthMm:0.#} mm", null)).ToList();
        return WriterJob.Make(settings, bytes, summaries, shapes,
            $"Row of {plain.Count} squares, top-left corner at {corner.X:0.#}, {topMm:0.#} mm from the laser's home corner. {dpi} DPI.",
            step == 1 ? ["This job is in 3D mode."] : []);
    }
}
