using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 8: the same fill test at three job resolutions, to see how fine the laser can engrave.</summary>
public static class ResolutionExperiment
{
    private const double SquareMm = 15;
    private const double BarWidthMm = 1;
    private const double SpaceMm = 4;
    private static readonly double[] GapsMm = [0.4, 0.3, 0.2, 0.1, 0.05];
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        8, ExperimentGroup.MeasuringTheMachine, "How fine can it engrave?",
        "One job per resolution (250, 500, 1000 DPI by default, set with the dpis list; one value per step). Each job is one fill pen at power 30, speed 50: " +
        "a 15 mm square and five pairs of 15 mm bars, 1 mm wide, with gaps of 0.4, 0.3, 0.2, 0.1 and 0.05 mm. " +
        "Dad's text says coarse, medium and fine, never the numbers. Look for the smallest gap that still shows two bars, and note each job's time.",
        false,
        [
            new ExperimentParameter("dpis", "Resolution of each step, coarse to fine", ParameterUnit.Dpi, [250, 500, 1000], 200, 1000, 3, 3),
            new ExperimentParameter("power", "Power of the fill", ParameterUnit.Power, [30], 1, 100),
            new ExperimentParameter("speed", "Speed of the fill", ParameterUnit.Speed, [50], 1, 90),
        ],
        [
            Step(1, "Coarse", "coarse", "Coarse"),
            Step(2, "Medium", "medium", "Medium"),
            Step(3, "Fine", "fine", "Fine"),
        ]);

    private static ExperimentStep Step(int number, string title, string how, string word) => new(
        $"{title} engraving",
        "A piece of plain wood, flat and held down",
        [
            number == 1
                ? "Put a piece of wood on the table at the front left."
                : "Put a new piece of wood on the table at the front left. Do not reuse the earlier piece.",
            $"With a pencil, write \"{number}\" in a corner of the wood.",
            $"Send the job and press Start on the laser. Start a timer when the head starts moving ({how} engraving).",
        ],
        [
            "A filled square, and five pairs of thin bars beside it. The gap between the bars gets smaller from left to right.",
            "Look at each pair, with a magnifier if you have one. Find the last pair that still shows two separate bars.",
            "When the head stops, stop the timer. Tell Chris the pair number, counted from the left, and the time.",
        ],
        context => Build(context, number, word),
        ["If the wood catches fire, press Stop on the laser and tell Chris."],
        "Compare the smallest gap that still shows two bars across the three resolutions, and the times.");

    private static LaserJob Build(ExperimentContext context, int step, string word)
    {
        int dpi = (int)context.Values.List("dpis")[step - 1];
        Configuration.LaserSettings settings = context.Settings.WithDpi(dpi);
        double widthMm = SquareMm + SpaceMm + GapsMm.Sum(g => 2 * BarWidthMm + g) + (GapsMm.Length - 1) * SpaceMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(settings, widthMm, SquareMm);

        PenWork pen = new() { Name = "Fill", Detail = "Fill", Power = context.Values.One("power"), Speed = context.Values.One("speed") };
        pen.Fills.Add(new FillRegion([ExperimentShapes.Rectangle(settings, corner.X, corner.Y, SquareMm, SquareMm)], EvenOdd: false));
        double x = corner.X + SquareMm + SpaceMm;
        foreach (double gap in GapsMm)
        {
            pen.Fills.Add(new FillRegion([ExperimentShapes.Rectangle(settings, x, corner.Y, BarWidthMm, SquareMm)], EvenOdd: false));
            x += BarWidthMm + gap;
            pen.Fills.Add(new FillRegion([ExperimentShapes.Rectangle(settings, x, corner.Y, BarWidthMm, SquareMm)], EvenOdd: false));
            x += BarWidthMm + SpaceMm;
        }
        return JobBuilder.Build(settings, Self.Value.JobName(step, word), [pen], [], allowMove: false);
    }
}
