using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 15: the same fill square four times, with less and less blank space before and after each row.</summary>
public static class RunUpExperiment
{
    private const double SquareMm = 20;
    private const string Detail = "At the default speed 90 and 500 DPI the padding on each side of a row is {0} bytes at scale 1, {1} at 0.75, {2} at 0.5 and {3} at 0.25.";
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        15, ExperimentGroup.FillSettings, "Less room before each row",
        "Before each fill row the head needs room to get up to speed, and the job leaves blank bytes on both sides. RunUpScale shrinks them. " +
        "One 20 mm fill square per job, since the scale is per job: four steps, scales list [1, 0.75, 0.5, 0.25] (exactly 4) at speed 90, power 25. " +
        Padding() +
        " Padding rounds half to even, so the scale and the byte count differ. The burning pixels do not move. Watch for darker or rounded left and right edges at the smaller scales. Not run on the laser.",
        false,
        [
            new ExperimentParameter("speed", "Speed of the fill", ParameterUnit.Speed, [90], 1, 90),
            new ExperimentParameter("power", "Power of the fill", ParameterUnit.Power, [25], 1, 100),
            new ExperimentParameter("scales", "Run-up of each square, as a fraction of the usual", ParameterUnit.Count, [1, 0.75, 0.5, 0.25], 0.25, 1, 4, 4),
        ],
        [Step(1), Step(2), Step(3), Step(4)]);

    private static string Padding()
    {
        int tenths = PenSetting.FromPercent(90, 25).SpeedTenths;
        return string.Format(Detail, Pad(tenths, 1.0), Pad(tenths, 0.75), Pad(tenths, 0.5), Pad(tenths, 0.25));
    }

    private static int Pad(int speedTenths, double scale) => MercuryMachine.RasterPadBytes(speedTenths, 500, scale);

    private static ExperimentStep Step(int number) => new(
        $"Square {number} of 4",
        FillSettingsText.Wood,
        FillSettingsText.SetUp(number, timed: true, untried: number > 1),
        [
            "A filled square.",
            "When the head stops, stop the timer.",
            "Look at the left and right edges of the square, with a magnifier if you have one. Are they straight and the same darkness as the middle, or darker or rounded? Tell Chris what you see, and the time.",
        ],
        context => Build(context, number),
        FillSettingsText.IfFire,
        "Each step is one job with its own RunUpScale. Compare the edges and the time across the four pieces.");

    private static LaserJob Build(ExperimentContext context, int step)
    {
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, SquareMm, SquareMm);
        PenWork pen = ExperimentShapes.FillSquare(context.Settings, "Fill", context.Values.One("power"), context.Values.One("speed"),
            corner.X, corner.Y, SquareMm);
        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, "RunUp"), [pen], [], allowMove: false,
            options: new JobOptions { RunUpScale = context.Values.List("scales")[step - 1] });
    }
}
