using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 1: a grid of fill squares and a grid of outlined squares, to find settings for a new material.</summary>
public static class MaterialSettingsExperiment
{
    private const double CellMm = 5;
    private const double GapMm = 3;
    private const double MarginMm = 3;
    private const int MaxSettings = 16;
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        1, ExperimentGroup.Everyday, "Find settings for a new material",
        "Today's TestPattern idea with every number a parameter. Fill squares first (pens 1 to n, rows are speeds, columns are powers), " +
        "then outlined squares to the right, then one border on the last pen. At most 16 pens in all. The squares are 5 mm: lines that short may never reach the faster outline speeds (docs/firmware/motion.md), so trust the slow rows more.",
        false,
        [
            new ExperimentParameter("fillPowers", "Power of each column of fill squares", ParameterUnit.Power, [20, 40, 60], 1, 100, 1, 15),
            new ExperimentParameter("fillSpeeds", "Speed of each row of fill squares", ParameterUnit.Speed, [50, 30], 1, 90, 1, 15),
            new ExperimentParameter("outlinePowers", "Power of each column of outlined squares", ParameterUnit.Power, [10, 20, 40], 1, 100, 1, 15),
            new ExperimentParameter("outlineSpeeds", "Speed of each row of outlined squares", ParameterUnit.Speed, [5, 15], 1, 90, 1, 15),
            new ExperimentParameter("borderPower", "Power of the line around everything", ParameterUnit.Power, [100], 1, 100),
            new ExperimentParameter("borderSpeed", "Speed of the line around everything", ParameterUnit.Speed, [2], 1, 90),
        ],
        [
            new ExperimentStep(
                "Try a grid of squares",
                "A scrap of the material you want to test",
                [
                    "Put the scrap on the table at the front left, flat and held down.",
                ],
                [
                    "The left squares are filled in, the right ones are outlines, and a line goes around them all at the end.",
                    "The line around them may go right through and set the piece loose; that is fine.",
                    "Pick the filled square and the outlined square you like best. Count the filled squares and the outlined squares separately, each from its own left side, and count rows from the back of the table. Tell Chris which ones.",
                ],
                Build,
                ["If it smokes a lot or catches fire, press Stop on the laser and tell Chris."],
                "Fill squares are pens 1 to n, outlines follow, the border is the last pen. Read the pen table in the report for each square's numbers."),
        ])
    {
        Version = 2,
    };

    private static LaserJob Build(ExperimentContext context)
    {
        IReadOnlyList<double> fillPowers = context.Values.List("fillPowers");
        IReadOnlyList<double> fillSpeeds = context.Values.List("fillSpeeds");
        IReadOnlyList<double> outlinePowers = context.Values.List("outlinePowers");
        IReadOnlyList<double> outlineSpeeds = context.Values.List("outlineSpeeds");

        int squares = fillPowers.Count * fillSpeeds.Count + outlinePowers.Count * outlineSpeeds.Count;
        if (squares + 1 > MaxSettings)
        {
            throw new InvalidOperationException(
                $"That makes {squares} squares, and the laser holds {MaxSettings} settings in one job, one of them for the border. Use fewer powers or speeds.");
        }

        double step = CellMm + GapMm;
        int columns = fillPowers.Count + outlinePowers.Count;
        int rows = Math.Max(fillSpeeds.Count, outlineSpeeds.Count);
        double widthMm = 2 * MarginMm + columns * CellMm + (columns - 1) * GapMm;
        double heightMm = 2 * MarginMm + rows * CellMm + (rows - 1) * GapMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(context, widthMm, heightMm);

        List<PenWork> pens = [];
        for (int row = 0; row < fillSpeeds.Count; row++)
        {
            for (int col = 0; col < fillPowers.Count; col++)
            {
                pens.Add(ExperimentShapes.FillSquare(context.Settings, $"Fill {pens.Count + 1}", fillPowers[col], fillSpeeds[row],
                    corner.X + MarginMm + col * step, corner.Y + MarginMm + row * step, CellMm));
            }
        }
        for (int row = 0; row < outlineSpeeds.Count; row++)
        {
            for (int col = 0; col < outlinePowers.Count; col++)
            {
                pens.Add(ExperimentShapes.OutlineBox(context.Settings, $"Line {pens.Count + 1}", outlinePowers[col], outlineSpeeds[row],
                    corner.X + MarginMm + (fillPowers.Count + col) * step, corner.Y + MarginMm + row * step, CellMm, CellMm));
            }
        }
        pens.Add(ExperimentShapes.OutlineBox(context.Settings, "Border", context.Values.One("borderPower"), context.Values.One("borderSpeed"),
            corner.X, corner.Y, widthMm, heightMm));

        return JobBuilder.Build(context.Settings, Self.Value.JobName(1, "Grid"), pens, [], allowMove: false);
    }
}
