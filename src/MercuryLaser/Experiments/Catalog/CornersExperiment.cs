using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 12: a sharp star drawn as 10 points and as many tiny pieces, with the laser's panel power ramp off, then on.</summary>
public static class CornersExperiment
{
    /// <summary>
    /// The line in dad's setup that points to the laser's panel menu. One edit when Chris supplies the menu path.
    /// </summary>
    public const string PanelRampSteps = "On the laser's panel: (Chris will tell you the menu steps)";

    private const double StarMm = 60;
    private const double GapMm = 15;
    private const double InnerRatio = 0.381966;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        12, ExperimentGroup.MeasuringTheMachine, "Corners",
        "A five-point star 60 mm across (pen 1, 10 points) and beside it the same star with every edge split into 1 mm pieces (pen 2). Line work only. " +
        "Step 1 runs with the panel power ramp off, step 2 with it on. Chris must fill in the menu path before dad runs it: " +
        "the placeholder in the setup is CornersExperiment.PanelRampSteps, one edit. Compare dark dots at the corners and how round they are.",
        false,
        [
            new ExperimentParameter("power", "Power of both stars", ParameterUnit.Power, [30], 1, 100),
            new ExperimentParameter("speed", "Speed of both stars", ParameterUnit.Speed, [10], 1, 90),
        ],
        [
            Step(1, "Power ramp off", "off", "Off"),
            Step(2, "Power ramp on", "on", "On"),
        ]);

    private static ExperimentStep Step(int number, string title, string state, string word) => new(
        title,
        "A piece of cardboard, flat and held down",
        [
            PanelRampSteps,
            $"Set the power ramp to {state}.",
            number == 1
                ? "Put a piece of cardboard on the table at the front left."
                : "Put a new piece of cardboard on the table at the front left. Do not reuse the first piece.",
            $"With a pencil, write \"{number}\" in a corner of the cardboard.",
            "Send the job and press Start on the laser.",
        ],
        [
            "Two stars are drawn, side by side.",
            "Look at the points of each star. Tell Chris if you see dark dots at the corners, and whether the corners look sharp or round.",
        ],
        context => Build(context, number, word),
        ["If the cardboard smokes a lot or catches fire, press Stop on the laser and tell Chris."],
        "Compare the two stars, and compare this step with the other one.");

    private static LaserJob Build(ExperimentContext context, int step, string word)
    {
        double power = context.Values.One("power");
        double speed = context.Values.One("speed");
        double radius = StarMm / 2;
        double halfWidth = radius * Math.Sin(72 * Math.PI / 180);
        double height = radius * (1 + Math.Cos(36 * Math.PI / 180));
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, 4 * halfWidth + GapMm, height);

        List<(double X, double Y)> points = [];
        for (int k = 0; k < 10; k++)
        {
            double angle = (-90 + 36 * k) * Math.PI / 180;
            double r = k % 2 == 0 ? radius : radius * InnerRatio;
            points.Add((r * Math.Cos(angle), r * Math.Sin(angle)));
        }

        PenWork sharp = new() { Name = "Few points", Detail = "Line", Power = power, Speed = speed };
        PenWork split = new() { Name = "Many pieces", Detail = "Line", Power = power, Speed = speed, KeepEveryPoint = true };
        double firstX = corner.X + halfWidth, secondX = firstX + 2 * halfWidth + GapMm, centerY = corner.Y + radius;
        sharp.Cuts.Add(Outline(context.Settings, points, firstX, centerY, splitEdges: false));
        split.Cuts.Add(Outline(context.Settings, points, secondX, centerY, splitEdges: true));
        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, word), [sharp, split], [], allowMove: false);
    }

    private static List<Point2> Outline(LaserSettings settings, List<(double X, double Y)> points, double centerXMm, double centerYMm, bool splitEdges)
    {
        List<Point2> path = [];
        for (int i = 0; i < points.Count; i++)
        {
            (double X, double Y) from = points[i];
            (double X, double Y) to = points[(i + 1) % points.Count];
            int pieces = splitEdges ? (int)Math.Ceiling(Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y))) : 1;
            for (int j = 0; j < pieces; j++)
            {
                double t = (double)j / pieces;
                path.Add(new Point2(
                    ExperimentLayout.Px(settings, centerXMm + from.X + (to.X - from.X) * t),
                    ExperimentLayout.Px(settings, centerYMm + from.Y + (to.Y - from.Y) * t)));
            }
        }
        path.Add(path[0]);
        return path;
    }
}
