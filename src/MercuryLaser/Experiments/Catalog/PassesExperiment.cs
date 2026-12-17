using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 6: fill squares done once, twice and three times, to see whether going over it again burns deeper.</summary>
public static class PassesExperiment
{
    private const double SquareMm = 20;
    private const double GapMm = 10;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        6, ExperimentGroup.MeasuringTheMachine, "Does going over it again burn deeper?",
        "20 mm fill squares, one pen each, with 1, 2 and 3 passes by default. Each pen repeats its own work for its passes.",
        false,
        [
            new ExperimentParameter("power", "Power of every square", ParameterUnit.Power, [30], 1, 100),
            new ExperimentParameter("speed", "Speed of every square", ParameterUnit.Speed, [50], 1, 90),
            new ExperimentParameter("passes", "How many times each square is gone over, left to right", ParameterUnit.Count, [1, 2, 3], 1, 10, 1, 8),
        ],
        [
            new ExperimentStep(
                "Squares gone over different numbers of times",
                "A piece of plain wood, flat and held down",
                [
                    "Put the wood on the table at the front left.",
                    "Send the job and press Start on the laser.",
                ],
                [
                    "The squares are gone over different numbers of times. Chris has the list, left to right.",
                    "When it is finished, look at the squares and run a fingernail across each one. Tell Chris whether each one is darker or deeper than the one before.",
                ],
                Build,
                ["If it smokes a lot or catches fire, press Stop on the laser and tell Chris."],
                "Square n is pen n with Passes from the list, left to right (1, 2, 3 by default; the job summary shows the actual passes per pen). Compare depth and darkness across the passes."),
        ]);

    private static LaserJob Build(ExperimentContext context)
    {
        IReadOnlyList<double> passes = context.Values.List("passes");
        double power = context.Values.One("power");
        double speed = context.Values.One("speed");
        double widthMm = passes.Count * SquareMm + (passes.Count - 1) * GapMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, widthMm, SquareMm);

        List<PenWork> pens = [];
        for (int i = 0; i < passes.Count; i++)
        {
            double left = corner.X + i * (SquareMm + GapMm);
            PenWork pen = new() { Name = $"Square {i + 1}", Detail = "Fill", Power = power, Speed = speed, Passes = (int)Math.Round(passes[i]) };
            pen.Fills.Add(new FillRegion([ExperimentShapes.Rectangle(context.Settings, left, corner.Y, SquareMm, SquareMm)], EvenOdd: false));
            pens.Add(pen);
        }
        return JobBuilder.Build(context.Settings, Self.Value.JobName(1, "Passes"), pens, [], allowMove: false);
    }
}
