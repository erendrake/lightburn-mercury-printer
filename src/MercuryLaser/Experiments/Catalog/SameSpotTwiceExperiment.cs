using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 11: the same small job sent twice without moving anything, to see whether it lands exactly on itself.</summary>
public static class SameSpotTwiceExperiment
{
    private const double SquareMm = 30;
    private const double CrossMm = 20;
    private const double GapMm = 10;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        11, ExperimentGroup.MeasuringTheMachine, "Same spot twice",
        "A 30 mm square outline and a 20 mm cross, one pen, line work only. Both steps send identical bytes (same job name too), so the window asks about a repeat send. " +
        "If the second pass lands exactly on the first, the lines look single.",
        false,
        [
            new ExperimentParameter("power", "Power of the lines", ParameterUnit.Power, [20], 1, 100),
            new ExperimentParameter("speed", "Speed of the lines", ParameterUnit.Speed, [10], 1, 90),
        ],
        [
            Step("First time",
                [
                    "Put a piece of cardboard on the table at the front left, flat and held down.",
                    "Send the job and press Start on the laser.",
                ],
                [
                    "A square and a cross are drawn.",
                    "Do not touch the cardboard. Go to the next step.",
                ]),
            Step("Second time",
                [
                    "Leave the cardboard exactly where it is. Do not touch it or the table.",
                    "Send the job. The window will ask whether you meant to send the same job again. Click Yes.",
                    "Press Start on the laser.",
                ],
                [
                    "The square and the cross are drawn again, on top of the first ones.",
                    "When it is done, look closely at the lines. Tell Chris whether each line looks like one line or two lines side by side.",
                ]),
        ]);

    private static ExperimentStep Step(string title, string[] setUp, string[] watchFor) => new(
        title,
        "A piece of cardboard, flat and held down",
        setUp,
        watchFor,
        Build,
        ["If the cardboard smokes a lot or catches fire, press Stop on the laser and tell Chris."],
        "Look at the lines under a magnifier: one line means the job lands on itself exactly, two means it drifts.");

    private static LaserJob Build(ExperimentContext context)
    {
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, SquareMm + GapMm + CrossMm, SquareMm);
        PenWork pen = ExperimentShapes.OutlineBox(context.Settings, "Lines", context.Values.One("power"), context.Values.One("speed"),
            corner.X, corner.Y, SquareMm, SquareMm);
        double crossLeft = corner.X + SquareMm + GapMm;
        double crossTop = corner.Y + (SquareMm - CrossMm) / 2;
        double middleX = crossLeft + CrossMm / 2, middleY = crossTop + CrossMm / 2;
        pen.Cuts.Add([Point(context, crossLeft, middleY), Point(context, crossLeft + CrossMm, middleY)]);
        pen.Cuts.Add([Point(context, middleX, crossTop), Point(context, middleX, crossTop + CrossMm)]);
        // The same name for both steps, so the two sends are the same job.
        return JobBuilder.Build(context.Settings, Self.Value.JobName(1, "Spot"), [pen], [], allowMove: false);
    }

    private static Point2 Point(ExperimentContext context, double xMm, double yMm) =>
        new(ExperimentLayout.Px(context.Settings, xMm), ExperimentLayout.Px(context.Settings, yMm));
}
