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
    private const double RuleFromFrontMm = 20;
    private const double TickMm = 5;
    private const double TickEveryMm = 100;
    private const double ShapeMm = 50;
    private const int CirclePoints = 360;
    private const double CircleCentreXMm = 60;
    private const double CircleCentreYMm = 355;
    private const double SquareLeftMm = 100;
    private const double SquareTopMm = 330;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        5, ExperimentGroup.MeasuringTheMachine, "Measuring sheet: edges, distance, round and square",
        "One job on a single pen: a cross (two 10 mm lines) centred 10 mm in from each corner of the 597 x 410 mm table (machine constants, not the Settings size), " +
        "a 500 mm line along the front with a 5 mm tick every 100 mm (30 mm from the left, 20 mm back from the front edge), " +
        "a 50 mm circle (360 points, centre 60 mm from the left and 355 mm from the back) and a 50 mm square (left edge 100 mm, top edge 330 mm) just behind the rule, so one 560 x 100 mm (22 x 4 inch) strip along the front, starting at the left side, carries the rule, circle, square and the front left cross. Needs the Settings bed to hold the drawing (right crosses reach 592 mm, front crosses 405 mm), otherwise the build refuses with the whole-table message. " +
        "Expected square diagonal 70.7 mm. Steps 2 to 5 send nothing.",
        false,
        [
            new ExperimentParameter("power", "Power of every line", ParameterUnit.Power, [30], 1, 100),
            new ExperimentParameter("speed", "Speed of every line", ParameterUnit.Speed, [10], 1, 90),
        ],
        [
            new ExperimentStep(
                "Draw the measuring sheet",
                "Cardboard: one strip 560 mm (22 inches) long and 100 mm (4 inches) deep along the front, and three pieces at least 50 mm (2 inches) square, one for each of the other corners",
                [
                    "Lay one strip of cardboard, 560 mm (22 inches) long and 100 mm (4 inches) deep, along the front edge, starting at the left side. This strip also covers the front left corner, so you do not need a separate piece there.",
                    "Lay one of the 50 mm (2 inch) pieces of cardboard over each of the other three corners of the table, lined up with the table edges. Hold everything down.",
                ],
                [
                    "A small cross is drawn in each corner. On the strip along the front, a long line with short marks, and behind it a circle and a square.",
                    "Keep the cardboard where it is for the next steps.",
                ],
                Build,
                [
                    "If a message says the sheet needs the whole table, tell Chris. The bed size in Settings may be smaller than the table.",
                    "If it smokes a lot or catches fire, press Stop on the laser and tell Chris.",
                ],
                "Crosses centred 10 mm in from each table corner, whatever the Settings bed. A Settings bed too small for the drawing (right crosses reach 592 mm, front crosses 405 mm) makes Build refuse with the whole-table message.") { MaterialGivesSize = true },
            Measure("Measure the crosses from the edges", "A ruler or tape measure, and the cardboard from the last step",
                [
                    "For each of the four crosses, measure from the middle of the cross to the left edge of the table, and to the front edge.",
                    "Write the four pairs of numbers down, in millimetres or inches, and tell Chris which unit.",
                ],
                ["The crosses at the left should be 10 mm from the left edge, and the ones at the right 587 mm. The crosses at the front should be 10 mm from the front edge, and the ones at the back 400 mm. (In inches: 0.4, 23.1 and 15.7.)"]),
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
                ["The circle should be 50 mm both ways. If one is longer, it is not round."]),
            Measure("Measure the square", "A ruler or tape measure",
                [
                    "Measure the two corner-to-corner lines of the square, and write both numbers down.",
                ],
                ["Both should be 70.7 mm. If they differ, the square is leaning."]),
        ])
    {
        CanMove = false,
    };

    private static ExperimentStep Measure(string title, string material, string[] setUp, string[] watchFor) => new(
        title, material, setUp, watchFor, null, null, "Nothing is sent. Expected, centre of each cross: 10 mm (left pair) or 587 mm (right pair) from the left edge; 10 mm (front pair) or 400 mm (back pair) from the front edge. Ticks 100 mm apart, 500 mm in all. Circle 50 mm both ways. Square diagonals 70.7 mm each.");

    private static LaserJob Build(ExperimentContext context)
    {
        // The drawing reaches CrossInMm + CrossArmMm / 2 past the cross centres at the right and front, so that is the bed it needs.
        // Settings stores inches to two decimals, so a full bed reads a little under the table; only the drawing's own extent counts.
        double needWidthMm = MercuryMachine.TableXmm - CrossInMm + CrossArmMm / 2;
        double needDepthMm = MercuryMachine.TableYmm - CrossInMm + CrossArmMm / 2;
        if (context.Settings.WorkspaceWidthMm < needWidthMm || context.Settings.WorkspaceHeightMm < needDepthMm)
        {
            throw new InvalidOperationException(
                $"This sheet needs the whole table ({MercuryMachine.TableXmm:0} x {MercuryMachine.TableYmm:0} mm). The bed size in Settings is smaller. Tell Chris.");
        }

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
        Point2 centre = new(CircleCentreXMm, CircleCentreYMm);
        List<Point2> circle = [];
        for (int i = 0; i <= CirclePoints; i++)
        {
            double angle = 2 * Math.PI * (i % CirclePoints) / CirclePoints;
            circle.Add(At(centre.X + radius * Math.Cos(angle), centre.Y + radius * Math.Sin(angle)));
        }
        pen.Cuts.Add(circle);
        pen.Cuts.Add(ExperimentShapes.Rectangle(context.Settings, SquareLeftMm, SquareTopMm, ShapeMm, ShapeMm));

        return JobBuilder.Build(context.Settings, Self.Value.JobName(1, "Sheet"), [pen], [], allowMove: false);
    }
}
