using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 13: thin fill bars at high speeds, rows both ways and one way only.</summary>
public static class RowDirectionExperiment
{
    private const double BarLengthMm = 40;
    private const double BarHeightMm = 3;
    private const double GapMm = 5;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        13, ExperimentGroup.FillSettings, "Both ways or one way",
        "LightBurn's Bi-directional fill. Three 40 x 3 mm bars, one pen each at the speeds list (first speed at the back), power 25. " +
        "Step 1 writes rows both ways, as the old driver does. Step 2 sets OneDirection: every row runs left to right. " +
        "Both burn the same pixels. Look at the left and right ends with a magnifier for a sawtooth at the faster speeds. " +
        "Dad times each job; one way should take longer. Not run on the laser.",
        false,
        [
            new ExperimentParameter("speeds", "Speed of each bar, back to front", ParameterUnit.Speed, [90, 70, 50], 1, 90, 2, 8),
            new ExperimentParameter("power", "Power of every bar", ParameterUnit.Power, [25], 1, 100),
        ],
        [
            Step(1, "Rows both ways", "Rows are laid down going both ways, as usual.", "Both"),
            Step(2, "Rows one way", "Every row goes the same way, so the head has to come back each time. Expect it to take longer.", "One"),
        ]);

    private static ExperimentStep Step(int number, string title, string how, string word) => new(
        title,
        FillSettingsText.Wood,
        FillSettingsText.SetUp(number, timed: true, untried: number == 2),
        [
            "Bars are filled in, one above the other. They are all the same size, each at its own speed.",
            how,
            "When the head stops, stop the timer.",
            "Look at the left and right ends of each bar, with a magnifier if you have one. Are they straight, or do they look like a saw blade? Counting from the back of the table, tell Chris what you see on each bar, and the time.",
        ],
        context => Build(context, number, word),
        number == 1
            ? FillSettingsText.IfFire
            : ["If the head hits the side or the bars come out in the wrong place, press Stop on the laser and tell Chris.", .. FillSettingsText.IfFire],
        number == 1
            ? "Default options: the old driver's row form. Compare with step 2, which sets OneDirection."
            : "OneDirection is code-shaped and not run on the laser. If the head misbehaves, the combined return move is the suspect.");

    private static LaserJob Build(ExperimentContext context, int step, string word)
    {
        IReadOnlyList<double> speeds = context.Values.List("speeds");
        double power = context.Values.One("power");
        double heightMm = speeds.Count * BarHeightMm + (speeds.Count - 1) * GapMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, BarLengthMm, heightMm);

        List<PenWork> pens = [];
        for (int i = 0; i < speeds.Count; i++)
        {
            double top = corner.Y + i * (BarHeightMm + GapMm);
            PenWork pen = new() { Name = $"Bar {i + 1}", Detail = "Fill", Power = power, Speed = speeds[i] };
            pen.Fills.Add(new FillRegion([ExperimentShapes.Rectangle(context.Settings, corner.X, top, BarLengthMm, BarHeightMm)], EvenOdd: false));
            pens.Add(pen);
        }

        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, word), pens, [], allowMove: false,
            options: new JobOptions { OneDirection = step == 2 });
    }
}
