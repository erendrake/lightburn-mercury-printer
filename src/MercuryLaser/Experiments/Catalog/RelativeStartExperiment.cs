using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 18: a small line job that starts where the head is, not at the table's corner.</summary>
public static class RelativeStartExperiment
{
    private const double InFromHeadMm = 15;
    private const double SquareMm = 10;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        18, ExperimentGroup.OnlyWhenChrisAsks, "Can a job start where the head is?",
        "Relative start (JobOptions.RelativeStart): the cut-only start with PU;PR<x>,<y>; measured from wherever the head is, no machine X offset, " +
        "no park at the end. Line work only, pen 1: a 10 mm square whose corner is 15 mm right of and 15 mm in front of the head. " +
        "The picture shows the square 15 mm in from the home corner; the job really lands relative to the head. If the laser homes before the job, " +
        "it lands near the back left instead, about 15 to 25 mm from the home corner on each axis, still on the table but with no wood under it " +
        "(the wood is near the middle), so it marks the bare table there. The whole job fits within 30 x 30 mm from the start, and the cross is " +
        "at least 35 mm in from every edge of the wood, so it lands on the wood. Answers whether a job can be placed by moving the head.",
        true,
        [
            new ExperimentParameter("power", "Power of the square", ParameterUnit.Power, [20], 1, 100),
            new ExperimentParameter("speed", "Speed of the square", ParameterUnit.Speed, [10], 1, 90),
        ],
        [
            new ExperimentStep(
                "Square next to a pencil cross",
                "A piece of scrap wood at least 76 mm (3 inches) across, flat and held down",
                [
                    ChrisAsksText.OnlyWhenAsked,
                    FillSettingsText.UntriedText,
                    "Put the wood near the middle of the table, flat and held down.",
                    "With a pencil, draw a small cross in the middle of the wood, at least 35 mm (about 1 and a half inches) in from every edge.",
                    "Use the arrow buttons on the laser's panel to move the head until the red dot is right on the cross.",
                ],
                [
                    "A small square outline should be drawn a little to the right of the cross and a little toward you.",
                    "If the head first goes to the back left corner of the table, the square may be drawn near that corner instead. That is a useful answer too. Let it finish.",
                    "Tell Chris where the square was drawn: next to the cross, near the back left corner, or somewhere else.",
                ],
                Build,
                [
                    ChrisAsksText.PanelError,
                    "If the wood smokes a lot or catches fire, press Stop on the laser and tell Chris.",
                ],
                "Expect the square's top-left corner 15 mm right of and 15 mm in front of the cross.") { MaterialGivesSize = true },
        ])
    {
        CanMove = false,
    };

    private static LaserJob Build(ExperimentContext context)
    {
        double power = context.Values.One("power"), speed = context.Values.One("speed");
        int dpi = context.Settings.Dpi;
        List<Point2> square = WriterJob.Square(InFromHeadMm, InFromHeadMm, SquareMm);

        JobWriter writer = new(dpi, Self.Value.JobName(1, "Head"), [PenSetting.FromPercent(speed, power)],
            new JobOptions { RelativeStart = true });
        writer.CutPath(1, WriterJob.Pixels(square, dpi));
        byte[] bytes = writer.Finish(null);                             // no park: the top of the table is not known

        return WriterJob.Make(context.Settings, bytes,
            [new PenSummary(1, "Square", "Line", power, speed, 1, "line 1 path(s)", null)],
            [WriterJob.Lines(1, square)],
            "A 10 mm square outline, its corner 15 mm right of and 15 mm in front of where the head is when the job starts. " +
            "The picture shows it 15 mm in from the home corner, where it lands if the laser goes home first.",
            ["The job starts where the head is, so the picture is only a guide."]);
    }
}
