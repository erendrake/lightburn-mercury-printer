using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 19: settings sent again partway through a job, always as a full block of 16.</summary>
public static class PenChangeExperiment
{
    private const double SquareMm = 10;
    private const double GapMm = 5;
    private static readonly Lazy<Experiment> Self = new(Create);

    private static readonly string[] WatchFor =
    [
        "Two square outlines are drawn, the left one first.",
        "Tell Chris whether the two squares look the same, or one is clearly darker, and which one.",
    ];

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        19, ExperimentGroup.OnlyWhenChrisAsks, "Can a setting change partway through a job?",
        "Version 3 is version 2 with smaller squares. Version 2 came after the runs of 2026-12-19. Version 1's step 1 sent one lone VS;FS; pair partway: it worked, but it seems to have moved " +
        "every later pen one place along, so its step 2 came out reversed. Both steps now send all 16 pairs partway " +
        "through the line work (JobWriter.RedefinePens: PU; then the pairs), and both start from a restart. " +
        "Step 1: square A on pen 1 at lowPower, a block with pen 1 at highPower, then square B on pen 1. " +
        "Step 2: square A on pen 1, a block with pen 2 at highPower, then square C on pen 2, whose header setting is lowPower. " +
        "Every other pen is as in the header. Ran 2026-12-21: faint then dark on both. That does not make it safe: in 27, with 16 outlines before each block, most of them seem to have taken the next block's settings. So no job but this one and 29 changes settings partway. " +
        "Dark then faint means the places are off again: restart, then run experiment 4 step 1 as a check.",
        true,
        [
            new ExperimentParameter("lowPower", "Power of the first square, and of the header settings", ParameterUnit.Power, [10], 1, 100),
            new ExperimentParameter("highPower", "Power sent partway through", ParameterUnit.Power, [90], 1, 100),
            new ExperimentParameter("speed", "Speed of every square", ParameterUnit.Speed, [10], 1, 90),
        ],
        [
            new ExperimentStep(
                "The same setting changed partway",
                ChrisAsksText.Cardboard,
                [
                    ChrisAsksText.OnlyWhenAsked,
                    ChrisAsksText.Restart,
                    FillSettingsText.UntriedText,
                    "Put a piece of cardboard on the table at the front left.",
                    ChrisAsksText.Number(1, "cardboard"),
                ],
                WatchFor,
                context => Build(context, 1),
                [ChrisAsksText.PanelError, ChrisAsksText.CardboardFire],
                "Square A pen 1 low, a block of 16 pairs (pen 1 high), square B pen 1."),
            new ExperimentStep(
                "A second setting changed partway",
                ChrisAsksText.Cardboard,
                [
                    ChrisAsksText.Restart,
                    FillSettingsText.UntriedText,
                    "Put a new piece of cardboard on the table at the front left. Do not reuse the first piece.",
                    ChrisAsksText.Number(2, "cardboard"),
                ],
                WatchFor,
                context => Build(context, 2),
                [ChrisAsksText.PanelError, ChrisAsksText.CardboardFire],
                "Square A pen 1 low, a block of 16 pairs (pen 2 high), square C pen 2 (header low)."),
        ])
    {
        Version = 3,
    };

    private static LaserJob Build(ExperimentContext context, int step)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        double low = context.Values.One("lowPower"), high = context.Values.One("highPower"), speed = context.Values.One("speed");
        PenSetting lowSetting = PenSetting.FromPercent(speed, low), highSetting = PenSetting.FromPercent(speed, high);

        Point2 corner = ExperimentLayout.FrontLeftMm(context, 2 * SquareMm + GapMm, SquareMm);
        double secondLeft = corner.X + SquareMm + GapMm;
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, secondLeft + SquareMm, corner.Y + SquareMm);
        List<Point2> first = WriterJob.Square(corner.X, corner.Y, SquareMm);
        List<Point2> second = WriterJob.Square(secondLeft, corner.Y, SquareMm);

        int secondPen = step == 1 ? 1 : 2;
        List<PenSetting> header = step == 1 ? [lowSetting] : [lowSetting, lowSetting];
        JobWriter writer = new(dpi, Self.Value.JobName(step, step == 1 ? "SamePen" : "NextPen"), header);
        writer.CutPath(1, WriterJob.Pixels(first, dpi));

        // The second square's pen high; every other pen exactly as the header has it.
        List<PenSetting> block = [.. header, .. Enumerable.Repeat(PenSetting.Unused, MercuryMachine.Pens - header.Count)];
        block[secondPen - 1] = highSetting;
        writer.RedefinePens(block);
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
            $"Two 10 mm square outlines, the left one's top-left corner at {corner.X:0.#}, {corner.Y:0.#} mm from the laser's home corner.",
            ["Settings are sent again between the two squares, which the old driver never does."]);
    }
}
