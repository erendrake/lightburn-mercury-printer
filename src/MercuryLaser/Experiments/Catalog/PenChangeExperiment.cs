using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 19: settings sent again partway through a job, one pair and then a full block of 16.</summary>
public static class PenChangeExperiment
{
    private const double SquareMm = 20;
    private const double GapMm = 10;
    private static readonly Lazy<Experiment> Self = new(Create);

    private static readonly string[] WatchFor =
    [
        "Two square outlines are drawn, the left one first.",
        "Tell Chris whether the two squares look the same, or one is clearly darker, and which one.",
    ];

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        19, ExperimentGroup.OnlyWhenChrisAsks, "Can a setting change partway through a job?",
        "Settings sent again partway through the line work (JobWriter.RedefinePens): PU; then VS;FS; pairs, which the driver only ever writes in the header. " +
        "Step 1: square A on pen 1 at lowPower, then one pair at highPower, then square B on pen 1 (SP1 sent again). " +
        "Step 2: square A on pen 1, then a full block of 16 with pen 2 at highPower (the rest as in the header), then square C on pen 2, " +
        "whose header setting is lowPower. B or C darker than A means that form works, and the 16-setting limit could go. " +
        "The same darkness means the laser ignores it. Which pen a single pair sets is not known; here it can only be pen 1.",
        true,
        [
            new ExperimentParameter("lowPower", "Power of the first square, and of the header settings", ParameterUnit.Power, [10], 1, 100),
            new ExperimentParameter("highPower", "Power sent partway through", ParameterUnit.Power, [90], 1, 100),
            new ExperimentParameter("speed", "Speed of every square", ParameterUnit.Speed, [10], 1, 90),
        ],
        [
            new ExperimentStep(
                "One setting changed partway",
                ChrisAsksText.Cardboard,
                [
                    ChrisAsksText.OnlyWhenAsked,
                    FillSettingsText.UntriedText,
                    "Put a piece of cardboard on the table at the front left.",
                    ChrisAsksText.Number(1, "cardboard"),
                ],
                WatchFor,
                context => Build(context, 1),
                [ChrisAsksText.PanelError, ChrisAsksText.CardboardFire],
                "Square A pen 1 low, one VS;FS; pair (high), square B pen 1."),
            new ExperimentStep(
                "Every setting sent again partway",
                ChrisAsksText.Cardboard,
                [
                    FillSettingsText.UntriedText,
                    "Put a new piece of cardboard on the table at the front left. Do not reuse the first piece.",
                    ChrisAsksText.Number(2, "cardboard"),
                ],
                WatchFor,
                context => Build(context, 2),
                [ChrisAsksText.PanelError, ChrisAsksText.CardboardFire],
                "Square A pen 1 low, a block of 16 pairs (pen 2 high), square C pen 2 (header low)."),
        ]);

    private static LaserJob Build(ExperimentContext context, int step)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        double low = context.Values.One("lowPower"), high = context.Values.One("highPower"), speed = context.Values.One("speed");
        PenSetting lowSetting = PenSetting.FromPercent(speed, low), highSetting = PenSetting.FromPercent(speed, high);

        Point2 corner = ExperimentLayout.FrontLeftMm(settings, 2 * SquareMm + GapMm, SquareMm);
        double secondLeft = corner.X + SquareMm + GapMm;
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, secondLeft + SquareMm, corner.Y + SquareMm);
        List<Point2> first = WriterJob.Square(corner.X, corner.Y, SquareMm);
        List<Point2> second = WriterJob.Square(secondLeft, corner.Y, SquareMm);

        int secondPen = step == 1 ? 1 : 2;
        JobWriter writer = step == 1
            ? new JobWriter(dpi, Self.Value.JobName(1, "OnePair"), [lowSetting])
            : new JobWriter(dpi, Self.Value.JobName(2, "AllSixteen"), [lowSetting, lowSetting]);
        writer.CutPath(1, WriterJob.Pixels(first, dpi));
        if (step == 1)
        {
            writer.RedefinePens([highSetting]);
        }
        else
        {
            // Pen 2 high; every other pen exactly as the header has it.
            List<PenSetting> block = [lowSetting, highSetting];
            block.AddRange(Enumerable.Repeat(PenSetting.Unused, MercuryMachine.Pens - 2));
            writer.RedefinePens(block);
        }

        writer.CutPath(secondPen, WriterJob.Pixels(second, dpi));
        byte[] bytes = writer.Finish(WriterJob.ParkX(settings, secondLeft + SquareMm, dpi));

        List<PenSummary> pens = step == 1
            ? [new PenSummary(1, "Squares", "Line", low, speed, 1, "line 2 path(s), sent again at power " + high, null)]
            :
            [
                new PenSummary(1, "Left square", "Line", low, speed, 1, "line 1 path(s)", null),
                new PenSummary(2, "Right square", "Line", low, speed, 1, "line 1 path(s), sent again at power " + high, null),
            ];
        return WriterJob.Make(settings, bytes, pens,
            [WriterJob.Lines(1, first), WriterJob.Lines(secondPen, second)],
            $"Two 20 mm square outlines, the left one's top-left corner at {corner.X:0.#}, {corner.Y:0.#} mm from the laser's home corner.",
            ["Settings are sent again between the two squares, which the old driver never does."]);
    }
}
