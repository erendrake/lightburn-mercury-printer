using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 2: a row of fill squares from the lowest power up, to see which is the first to leave a mark.</summary>
public static class FaintestMarkExperiment
{
    private const double CellMm = 10;
    private const double GapMm = 5;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        2, ExperimentGroup.Everyday, "The faintest mark",
        "Fill squares at power 1 to 15 on one speed, one pen each, square 1 at the left. The same job is sent on cardboard, then on wood.",
        false,
        [
            new ExperimentParameter("powers", "Power of each square, left to right", ParameterUnit.Power,
                [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15], 1, 100, 1, 15),
            new ExperimentParameter("speed", "Speed of every square", ParameterUnit.Speed, [50], 1, 90),
        ],
        [
            Step(1, "On cardboard", "A piece of cardboard, flat and held down", "Card"),
            Step(2, "On wood", "A piece of plain wood, flat and held down", "Wood"),
        ]);

    private static ExperimentStep Step(int number, string title, string material, string word) => new(
        title,
        material,
        [
            "Put the material on the table at the front left.",
            "Send the job and press Start on the laser.",
        ],
        [
            "A row of squares is filled in, the left one with the least power.",
            "Count from the left and find the first square that shows a mark. Tell Chris its number.",
        ],
        context => Build(context, number, word),
        ["If it smokes a lot or catches fire, press Stop on the laser and tell Chris."],
        "Both steps send the same job. Compare the lowest power that marks cardboard with the one that marks wood.");

    private static LaserJob Build(ExperimentContext context, int step, string word)
    {
        IReadOnlyList<double> powers = context.Values.List("powers");
        double speed = context.Values.One("speed");
        double widthMm = powers.Count * CellMm + (powers.Count - 1) * GapMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, widthMm, CellMm);

        List<PenWork> pens = [];
        for (int i = 0; i < powers.Count; i++)
        {
            pens.Add(ExperimentShapes.FillSquare(context.Settings, $"Square {i + 1}", powers[i], speed,
                corner.X + i * (CellMm + GapMm), corner.Y, CellMm));
        }
        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, word), pens, [], allowMove: false);
    }
}
