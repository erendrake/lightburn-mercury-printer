using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 10: a 50 mm square cut out of a 70 mm square, to measure how wide the cut is.</summary>
public static class CutWidthExperiment
{
    private const double PieceMm = 50;
    private const double OuterMm = 70;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        10, ExperimentGroup.MeasuringTheMachine, "How wide is the cut?",
        "The 50 mm square is cut first (pen 1), then a 70 mm square around it (pen 2) frees the frame. The piece is smaller than 50 mm and the hole larger " +
        "by the cut width on each side, so (hole - piece) / 2 is the cut width. Chris must write the wording of CuttingThroughExperiment.FireResponse before dad runs it, and set the speed from experiment 9. " +
        "Until then this stays only-when-Chris-asks, as experiment 9 does. Use settings that cut the material through (experiment 9).",
        true,
        [
            new ExperimentParameter("power", "Power of both squares", ParameterUnit.Power, [100], 1, 100),
            new ExperimentParameter("speed", "Speed of both squares", ParameterUnit.Speed, [1.5], 0.5, 20),
        ],
        [
            new ExperimentStep(
                "Cut a square out",
                "The plywood or acrylic you cut with, flat and held down",
                [
                    ChrisAsksText.OnlyWhenAsked,
                    CuttingThroughExperiment.SafetyLine,
                    "Do this after the cutting-through test (experiment 9). Use the speed that cut all the way through; Chris will give you the number.",
                    "Put the material on the table at the front left, with room under it so the pieces can drop out.",
                ],
                [
                    "A square is cut out, and then a bigger square around it.",
                    "When it is done, take out the small square piece and look at the hole it left in the frame.",
                    "Measure the piece across and the hole across with calipers. Tell Chris both numbers.",
                ],
                Build,
                ["If the material catches fire, press Stop on the laser. " + CuttingThroughExperiment.FireResponse],
                "Cut width = (hole - piece) / 2. If the piece does not fall out, the settings do not cut through; repeat experiment 9."),
        ]);

    private static LaserJob Build(ExperimentContext context)
    {
        double power = context.Values.One("power");
        double speed = context.Values.One("speed");
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, OuterMm, OuterMm);
        double inset = (OuterMm - PieceMm) / 2;
        PenWork inner = ExperimentShapes.OutlineBox(context.Settings, "Piece", power, speed, corner.X + inset, corner.Y + inset, PieceMm, PieceMm);
        PenWork outer = ExperimentShapes.OutlineBox(context.Settings, "Frame", power, speed, corner.X, corner.Y, OuterMm, OuterMm);
        return JobBuilder.Build(context.Settings, Self.Value.JobName(1, "Width"), [inner, outer], [], allowMove: false);
    }
}
