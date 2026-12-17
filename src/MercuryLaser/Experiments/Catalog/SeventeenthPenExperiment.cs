using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 20: a job with 17 settings in its header, the 17th used first.</summary>
public static class SeventeenthPenExperiment
{
    private const double SquareMm = 20;
    private const double GapMm = 10;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        20, ExperimentGroup.OnlyWhenChrisAsks, "Does a 17th setting work?",
        "17 VS;FS; pairs in the header (JobOptions.ExtraHeaderPens): pens 1 to 16 at lowPower, the 17th at highPower. " +
        "Left square SP17, then right square SP1. The driver's PENMAX is 16 everywhere, so this is a guess. " +
        "Left darker: the 17th pair is read. Both the same: pen 17 falls back to some other setting. A panel error: the header or SP17 is refused.",
        true,
        [
            new ExperimentParameter("lowPower", "Power of the usual 16 settings", ParameterUnit.Power, [10], 1, 100),
            new ExperimentParameter("highPower", "Power of the 17th setting", ParameterUnit.Power, [90], 1, 100),
            new ExperimentParameter("speed", "Speed of every setting", ParameterUnit.Speed, [10], 1, 90),
        ],
        [
            new ExperimentStep(
                "Two squares, one with an extra setting",
                ChrisAsksText.Cardboard,
                [
                    ChrisAsksText.OnlyWhenAsked,
                    FillSettingsText.UntriedText,
                    "Put a piece of cardboard on the table at the front left.",
                ],
                [
                    "Two square outlines are drawn, the left one first.",
                    "Tell Chris whether the two squares look the same, or one is clearly darker, and which one.",
                ],
                Build,
                [ChrisAsksText.PanelError, ChrisAsksText.CardboardFire]),
        ]);

    private static LaserJob Build(ExperimentContext context)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        double low = context.Values.One("lowPower"), high = context.Values.One("highPower"), speed = context.Values.One("speed");
        PenSetting lowSetting = PenSetting.FromPercent(speed, low);

        Point2 corner = ExperimentLayout.FrontLeftMm(settings, 2 * SquareMm + GapMm, SquareMm);
        double secondLeft = corner.X + SquareMm + GapMm;
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, secondLeft + SquareMm, corner.Y + SquareMm);
        List<Point2> first = WriterJob.Square(corner.X, corner.Y, SquareMm);
        List<Point2> second = WriterJob.Square(secondLeft, corner.Y, SquareMm);

        const int ExtraPen = MercuryMachine.Pens + 1;
        JobWriter writer = new(dpi, Self.Value.JobName(1, "Pen17"), Enumerable.Repeat(lowSetting, MercuryMachine.Pens).ToList(),
            new JobOptions { ExtraHeaderPens = [PenSetting.FromPercent(speed, high)] });
        writer.CutPath(ExtraPen, WriterJob.Pixels(first, dpi));
        writer.CutPath(1, WriterJob.Pixels(second, dpi));
        byte[] bytes = writer.Finish(WriterJob.ParkX(settings, secondLeft + SquareMm, dpi));

        return WriterJob.Make(settings, bytes,
            [
                new PenSummary(1, "Right square", "Line", low, speed, 1, "line 1 path(s)", null),
                new PenSummary(ExtraPen, "Left square", "Line", high, speed, 1, "line 1 path(s), the 17th setting", null),
            ],
            [WriterJob.Lines(ExtraPen, first), WriterJob.Lines(1, second)],
            $"Two 20 mm square outlines, the left one's top-left corner at {corner.X:0.#}, {corner.Y:0.#} mm from the laser's home corner.",
            ["The header has 17 settings, one more than the old driver ever sends."]);
    }
}
