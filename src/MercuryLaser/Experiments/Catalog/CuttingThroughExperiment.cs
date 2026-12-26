using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 9: outlined squares at slower and slower speeds, full power, to see which cut all the way through.</summary>
public static class CuttingThroughExperiment
{
    /// <summary>The first line of setup: dad stays at the laser.</summary>
    public const string SafetyLine = "Stay at the laser and watch the whole time it runs.";

    /// <summary>What to do if a flame keeps burning after Stop. A placeholder until Chris writes the wording.</summary>
    public const string FireResponse = "If a flame keeps burning after you press Stop: (Chris will tell you what to do)";

    private const double GapMm = 3;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        9, ExperimentGroup.MeasuringTheMachine, "Cutting through",
        "Outlined squares, one pen each, at full power and speeds 3, 2, 1.5, 1 and 0.8 from left to right (set with the speeds list, up to 16). " +
        "Line work only. Chris must write the wording of FireResponse (what to do if a flame keeps burning after Stop) before dad runs it. " +
        "Until then this stays only-when-Chris-asks: Chris is with him for it and says what to do about a flame. " +
        "Tells which speed cuts 1/8 inch plywood through. The speed Max of 20 is far above anything that cuts plywood.",
        true,
        [
            new ExperimentParameter("speeds", "Speed of each square, left to right", ParameterUnit.Speed, [3, 2, 1.5, 1, 0.8], 0.5, 20, 1, 16),
            new ExperimentParameter("power", "Power of every square", ParameterUnit.Power, [100], 1, 100),
            new ExperimentParameter("squareMm", "Side of each square", ParameterUnit.Millimetres, [12], 5, 50),
        ],
        [
            new ExperimentStep(
                "Cut squares in plywood",
                "A piece of 1/8 inch plywood, flat and held down",
                [
                    ChrisAsksText.OnlyWhenAsked,
                    SafetyLine,
                    "Put the plywood on the table at the front left, with room under it so a piece can drop out.",
                ],
                [
                    "A row of squares is cut, the left one fastest and the right one slowest.",
                    "When it is done, lift the plywood gently. Count from the left which squares fall out. Tell Chris the number of the first square that fell out.",
                ],
                Build,
                ["If the plywood catches fire, press Stop on the laser. " + FireResponse],
                "Squares to the right of the first one that falls out should all fall out too. If one does not, the plywood varies; try again elsewhere."),
        ])
    {
        Version = 2,
    };

    private static LaserJob Build(ExperimentContext context)
    {
        IReadOnlyList<double> speeds = context.Values.List("speeds");
        double power = context.Values.One("power");
        double size = context.Values.One("squareMm");
        double widthMm = speeds.Count * size + (speeds.Count - 1) * GapMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(context, widthMm, size);

        List<PenWork> pens = [];
        for (int i = 0; i < speeds.Count; i++)
        {
            pens.Add(ExperimentShapes.OutlineBox(context.Settings, $"Square {i + 1}", power, speeds[i],
                corner.X + i * (size + GapMm), corner.Y, size, size));
        }
        return JobBuilder.Build(context.Settings, Self.Value.JobName(1, "Through"), pens, [], allowMove: false);
    }
}
