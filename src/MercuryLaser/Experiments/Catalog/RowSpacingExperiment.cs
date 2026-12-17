using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 16: the same fill square with every row, every second row and every fourth row sent.</summary>
public static class RowSpacingExperiment
{
    private const double SquareMm = 20;
    private const int Dpi = 500;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        16, ExperimentGroup.FillSettings, "Rows spaced apart",
        "LightBurn's Line Interval. Today one number sets both how far apart the rows are and how fine the detail is along each row (D50). " +
        "This keeps 500 DPI detail along each row and sends every row, every second or every fourth (RowStep 1, 2, 4; the steps list, exactly 3, each 1, 2 or 4). " +
        "One 20 mm fill square per job, power 30, speed 50. Watch for lighter and faster as the step grows, and stripes at 4. " +
        "If it works, a coarse line interval no longer coarsens the edges of letters. Not run on the laser.",
        false,
        [
            new ExperimentParameter("power", "Power of the fill", ParameterUnit.Power, [30], 1, 100),
            new ExperimentParameter("speed", "Speed of the fill", ParameterUnit.Speed, [50], 1, 90),
            new ExperimentParameter("steps", "Row step of each square: 1, 2 or 4", ParameterUnit.Count, [1, 2, 4], 1, 4, 3, 3),
        ],
        [Step(1), Step(2), Step(3)]);

    private static ExperimentStep Step(int number) => new(
        $"Square {number} of 3",
        FillSettingsText.Wood,
        FillSettingsText.SetUp(number, timed: true, untried: number > 1),
        [
            "A filled square.",
            "When the head stops, stop the timer.",
            number == 1
                ? "Look at the square, with a magnifier if you have one. Is it even, or does it show stripes? How dark is it? Tell Chris what you see, and the time."
                : "Look at the square, with a magnifier if you have one. Is it even, or does it show stripes? Put it next to the earlier pieces: is it lighter or darker than they are? Tell Chris what you see, and the time.",
        ],
        context => Build(context, number),
        FillSettingsText.IfFire,
        "RowStep from the steps list, at 500 DPI so the detail along each row stays fine. Compare lightness, stripes and time across the pieces.");

    private static LaserJob Build(ExperimentContext context, int step)
    {
        double rowStep = context.Values.List("steps")[step - 1];
        if (rowStep != 1 && rowStep != 2 && rowStep != 4)
        {
            throw new InvalidOperationException($"Each square can skip rows only in steps of 1, 2 or 4. Square {step} has {rowStep}.");
        }

        Configuration.LaserSettings settings = context.Settings.WithDpi(Dpi);
        Point2 corner = ExperimentLayout.FrontLeftMm(settings, SquareMm, SquareMm);
        PenWork pen = ExperimentShapes.FillSquare(settings, "Fill", context.Values.One("power"), context.Values.One("speed"),
            corner.X, corner.Y, SquareMm);
        return JobBuilder.Build(settings, Self.Value.JobName(step, "Rows"), [pen], [], allowMove: false,
            options: new JobOptions { RowStep = (int)rowStep });
    }
}
