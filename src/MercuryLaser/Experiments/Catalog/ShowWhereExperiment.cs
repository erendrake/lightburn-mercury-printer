using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Experiment 3: a zero-power outline, to show where a job will land without marking the material.
/// First on cardboard, straight after a dark line in the same setting, to see whether power 0 is really off.
/// </summary>
public static class ShowWhereExperiment
{
    private const double TestWidthMm = 60;
    private const double TestDepthMm = 40;
    private const double DarkSquareMm = 20;
    private const double GapMm = 10;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        3, ExperimentGroup.Everyday, "Show me where it will go",
        "Version 2. A power 0 setting may not turn the laser off: two runs on 2026-12-19 fit the laser keeping the place's last power when it is sent FS0 (docs/testing.md). " +
        "Steps 1 and 2 test that on cardboard. Step 1 burns a square with pen 1 at darkPower and darkSpeed, from a restart. " +
        "Step 2 traces a rectangle beside it with pen 1 at power 0 and the same speed, with no restart, so a kept power would show as a line as dark as the square. " +
        "No mark in step 2: power 0 is off, at least there. A mark: it is not, so do not use this experiment, and do not run experiment 24. " +
        "Step 3 is the everyday use, on the real material, only after a clean step 2.",
        false,
        [
            new ExperimentParameter("power", "Power of the line that should not mark", ParameterUnit.Power, [0], 0, 0),
            new ExperimentParameter("speed", "Speed of the line in step 3", ParameterUnit.Speed, [30], 1, 90),
            new ExperimentParameter("darkPower", "Power of the dark square in step 1", ParameterUnit.Power, [40], 10, 100),
            new ExperimentParameter("darkSpeed", "Speed of steps 1 and 2", ParameterUnit.Speed, [10], 1, 90),
            new ExperimentParameter("widthMm", "Width of the rectangle in step 3", ParameterUnit.Millimetres, [100], 10, 590),
            new ExperimentParameter("heightMm", "Depth of the rectangle in step 3", ParameterUnit.Millimetres, [60], 10, 400),
        ],
        [
            new ExperimentStep(
                "A dark square first",
                ChrisAsksText.Cardboard,
                [
                    ChrisAsksText.Restart,
                    "Put the cardboard on the table at the front left.",
                ],
                [
                    "One small square outline is drawn. It should be easy to see.",
                    "Leave the cardboard where it is and leave the laser on. Go straight to the next step.",
                ],
                context => Build(context, 1),
                [ChrisAsksText.PanelError, ChrisAsksText.CardboardFire],
                "Leaves a real power in the first setting, for step 2 to replace with 0."),
            new ExperimentStep(
                "A line that should not mark",
                "The same piece of cardboard, not moved. " + MaterialSize.Sentence(
                    ExperimentLayout.LeftMm + TestWidthMm + GapMm + DarkSquareMm, ExperimentLayout.FrontMarginMm + TestDepthMm,
                    MercuryMachine.TableXmm, MercuryMachine.TableYmm),
                ["Leave the cardboard exactly where it is. Do not switch the laser off."],
                [
                    "The head moves around a rectangle to the left of the dark square. It should not leave a mark.",
                    "Look closely, then tell Chris whether there is any line, and how dark it is next to the square.",
                ],
                context => Build(context, 2),
                ["If the rectangle leaves a mark, stop here and tell Chris. Do not do step 3."],
                "Same setting and speed as step 1, now at power 0.") { MaterialGivesSize = true },
            new ExperimentStep(
                "On the material",
                "Your material, in the place you want to work",
                [
                    "Only do this if step 2 left no mark. Once it has, you can come straight to this step next time.",
                    "Put your material on the table where you want to work.",
                ],
                [
                    "Watch the head as it moves around the rectangle. It should not leave a mark.",
                    "Check that the rectangle is where you want your work to go.",
                ],
                context => Build(context, 3),
                ["If the material gets marked, press Stop on the laser and tell Chris."],
                "Power 0 on a line-only job."),
        ])
    {
        Version = 2,
    };

    private static LaserJob Build(ExperimentContext context, int step)
    {
        ExperimentValues values = context.Values;
        double widthMm = step == 3 ? values.One("widthMm") : TestWidthMm;
        double depthMm = step == 3 ? values.One("heightMm") : TestDepthMm;
        double speed = values.One(step == 3 ? "speed" : "darkSpeed");
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, widthMm, depthMm);

        // The dark square lines up with the back of the rectangle, so step 1 already asks for a piece that holds both.
        PenWork pen = step == 1
            ? ExperimentShapes.OutlineBox(context.Settings, "Dark square", values.One("darkPower"), speed,
                corner.X + TestWidthMm + GapMm, corner.Y, DarkSquareMm, DarkSquareMm)
            : ExperimentShapes.OutlineBox(context.Settings, "Outline", values.One("power"), speed, corner.X, corner.Y, widthMm, depthMm);
        string word = step switch { 1 => "Dark", 2 => "Zero", _ => "Material" };
        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, word), [pen], [], allowMove: false);
    }
}
