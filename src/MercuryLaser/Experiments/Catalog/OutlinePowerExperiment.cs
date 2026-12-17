using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 4: a row of outlined squares, power rising left to right, with and without a small fill mark first.</summary>
public static class OutlinePowerExperiment
{
    private const double GapMm = 10;
    private const double MarkMm = 5;
    private const double MarkPower = 30;
    private const double MarkSpeed = 50;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        4, ExperimentGroup.MeasuringTheMachine, "Does each outline get its own power?",
        "Two unknowns about the line part of a job. (a) Every line-following job run so far also had fill work, which comes first; a job with only line work " +
        "uses a different start that has never run. (b) Each fill square gets its own power (16-pen grid), but lines with different settings in one job have not been compared. " +
        "Step 1 is line work only; step 2 adds a 5 mm fill mark on an extra last pen (power 30, speed 50) so (b) is answered either way. " +
        "The squares sit in the same places in both steps.",
        false,
        [
            new ExperimentParameter("powers", "Power of each outlined square, left to right", ParameterUnit.Power, [10, 25, 40, 55, 70], 1, 100, 1, 15),
            new ExperimentParameter("speed", "Speed of every outline", ParameterUnit.Speed, [10], 1, 90),
            new ExperimentParameter("squareMm", "Size of each square", ParameterUnit.Millimetres, [20], 5, 100),
        ],
        [
            new ExperimentStep(
                "Outlines only",
                "A piece of cardboard, flat and held down",
                [
                    "Put the cardboard on the table at the front left.",
                    "Send the job and press Start on the laser.",
                ],
                [
                    "If nothing happens at all, tell Chris, and then go on to the next step.",
                    "A row of outlined squares is drawn. The left one should be faint and each one after it darker.",
                ],
                context => Build(context, 1, false, "Lines"),
                ["If it smokes a lot or catches fire, press Stop on the laser and tell Chris."],
                "Line work only, no fill: tests the line-only start sequence (a). The squares are pens 1 to n, each with its own power; (b) is the per-pen line power."),
            new ExperimentStep(
                "A small fill mark first, then the outlines",
                "A new piece of cardboard, flat and held down",
                [
                    "Put the cardboard on the table at the front left.",
                    "Send the job and press Start on the laser.",
                ],
                [
                    "A small filled square is made first, at the left, and then the row of outlined squares.",
                    "Again the left outline should be faint and each one after it darker. Tell Chris if they all look the same.",
                ],
                context => Build(context, 2, true, "FillLines"),
                ["If it smokes a lot or catches fire, press Stop on the laser and tell Chris."],
                "The same squares after a fill mark, so (b) is answered even if the line-only start did not work in step 1."),
        ]);

    private static LaserJob Build(ExperimentContext context, int step, bool withMark, string word)
    {
        IReadOnlyList<double> powers = context.Values.List("powers");
        double speed = context.Values.One("speed");
        double size = context.Values.One("squareMm");
        double firstLeft = MarkMm + GapMm;
        double widthMm = firstLeft + powers.Count * size + (powers.Count - 1) * GapMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, widthMm, size);

        List<PenWork> pens = [];
        for (int i = 0; i < powers.Count; i++)
        {
            pens.Add(ExperimentShapes.OutlineBox(context.Settings, $"Line {i + 1}", powers[i], speed,
                corner.X + firstLeft + i * (size + GapMm), corner.Y, size, size));
        }
        if (withMark)
        {
            pens.Add(ExperimentShapes.FillSquare(context.Settings, "Mark", MarkPower, MarkSpeed, corner.X, corner.Y, MarkMm));
        }
        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, word), pens, [], allowMove: false);
    }
}
