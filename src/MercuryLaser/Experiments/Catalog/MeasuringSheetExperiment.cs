using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 5: crosses in the corners, a long line with ticks, a circle and a square, to measure edges, distance and shape.</summary>
public static class MeasuringSheetExperiment
{
    private const double CrossInMm = 10;
    private const double CrossArmMm = 10;
    private const double RuleLeftMm = 30;
    private const double RuleLengthMm = 500;
    private const double RuleFromFrontMm = 30;
    private const double TickMm = 5;
    private const double TickEveryMm = 100;
    private const double ShapeMm = 100;
    private const int CirclePoints = 360;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        5, ExperimentGroup.MeasuringTheMachine, "Measuring sheet: edges, distance, round and square",
        "One job on a single pen: a cross (two 10 mm lines) centred 10 mm in from each corner of the 597 x 410 mm table (machine constants, not the Settings size), " +
        "a 500 mm line along the front with a 5 mm tick every 100 mm (30 mm from the left, 30 mm back from the front edge), " +
        "a 100 mm circle (360 points) and a 100 mm square. Needs the Settings bed to be the full table, otherwise the build refuses with the bed-size message. " +
        "Expected square diagonal 141.4 mm. Steps 2 to 5 send nothing.",
        false,
        [
            new ExperimentParameter("power", "Power of every line", ParameterUnit.Power, [30], 1, 100),
            new ExperimentParameter("speed", "Speed of every line", ParameterUnit.Speed, [10], 1, 90),
        ],
        [
            new ExperimentStep(
                "Draw the measuring sheet",
                "Cardboard: a small piece in each corner of the table, and a long strip along the front, from the left side",
                [
                    "Lay a small piece of cardboard over each corner of the table, and a long strip along the front. Hold them down.",
                    "Send the job and press Start on the laser.",
                ],
                [
                    "A small cross is drawn in each corner, a long line with short marks along the front, and a circle and a square near the middle.",
                    "Keep the cardboard where it is for the next steps.",
                ],
                Build,
                [
                    "If a message says the drawing is off the bed, tell Chris. The bed size in Settings may be smaller than the table.",
                    "If it smokes a lot or catches fire, press Stop on the laser and tell Chris.",
                ],
                "Crosses centred 10 mm in from each table corner, whatever the Settings bed. A smaller Settings bed makes JobBuilder refuse."),
            Measure("Measure the crosses from the edges", "A ruler or tape measure, and the cardboard from the last step",
                [
                    "For each of the four crosses, measure from the middle of the cross to the left edge of the table, and to the front edge.",
                    "Write the four pairs of numbers down, in millimetres or inches, and tell Chris which unit.",
                ],
                ["Each cross should be 10 mm from both edges of its corner."]),
            Measure("Measure the long line", "A tape measure",
                [
                    "Lay the tape along the long line at the front, from the first short mark.",
                    "Write down how far the last short mark is from the first, and the distances between the marks.",
                ],
                ["The marks should be 100 mm apart, 500 mm in all."]),
            Measure("Measure the circle", "A ruler or tape measure",
                [
                    "Measure the circle across, and then from top to bottom.",
                    "Write both numbers down.",
                ],
                ["The circle should be 100 mm both ways. If one is longer, it is not round."]),
            Measure("Measure the square", "A ruler or tape measure",
                [
                    "Measure the two corner-to-corner lines of the square, and write both numbers down.",
                ],
                ["Both should be 141.4 mm. If they differ, the square is leaning."]),
        ]);

    private static ExperimentStep Measure(string title, string material, string[] setUp, string[] watchFor) => new(
        title, material, setUp, watchFor, null, null, "Nothing is sent. Compare with the expected values in the notes above.");

    private static LaserJob Build(ExperimentContext context)
    {
        Point2 At(double xMm, double yMm) => new(ExperimentLayout.Px(context.Settings, xMm), ExperimentLayout.Px(context.Settings, yMm));

        PenWork pen = new() { Name = "Marks", Detail = "Line", Power = context.Values.One("power"), Speed = context.Values.One("speed") };

        double[] xs = [CrossInMm, MercuryMachine.TableXmm - CrossInMm];
        double[] ys = [CrossInMm, MercuryMachine.TableYmm - CrossInMm];
        foreach (double x in xs)
        {
            foreach (double y in ys)
            {
                pen.Cuts.Add([At(x - CrossArmMm / 2, y), At(x + CrossArmMm / 2, y)]);
                pen.Cuts.Add([At(x, y - CrossArmMm / 2), At(x, y + CrossArmMm / 2)]);
            }
        }

        double ruleY = MercuryMachine.TableYmm - RuleFromFrontMm;
        pen.Cuts.Add([At(RuleLeftMm, ruleY), At(RuleLeftMm + RuleLengthMm, ruleY)]);
        for (double along = 0; along <= RuleLengthMm + 0.01; along += TickEveryMm)
        {
            pen.Cuts.Add([At(RuleLeftMm + along, ruleY), At(RuleLeftMm + along, ruleY - TickMm)]);
        }

        double radius = ShapeMm / 2;
        Point2 centre = new(150, 150);
        List<Point2> circle = [];
        for (int i = 0; i <= CirclePoints; i++)
        {
            double angle = 2 * Math.PI * (i % CirclePoints) / CirclePoints;
            circle.Add(At(centre.X + radius * Math.Cos(angle), centre.Y + radius * Math.Sin(angle)));
        }
        pen.Cuts.Add(circle);
        pen.Cuts.Add(ExperimentShapes.Rectangle(context.Settings, 300, 100, ShapeMm, ShapeMm));

        return JobBuilder.Build(context.Settings, Self.Value.JobName(1, "Sheet"), [pen], [], allowMove: false);
    }
}
