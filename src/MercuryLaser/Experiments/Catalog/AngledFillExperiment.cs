using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 14: an ordinary fill square, squares drawn with close lines at three angles, and a cross-hatch.</summary>
public static class AngledFillExperiment
{
    private const double SquareMm = 10;
    private const double GapMm = 3;
    private const int Dpi = 500;
    private static readonly double[] Angles = [0, 45, 90];
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        14, ExperimentGroup.FillSettings, "Filling with lines at an angle",
        "LightBurn's Scan Angle and Cross-Hatch. The laser's fill rows always run left to right, so an angled fill is built as line work: " +
        "closely spaced lines (Hatch.Lines, zigzag) in the line part of the job. Five 10 mm squares, left to right: ordinary fill (pen 1), lines at 0, 45 and 90 degrees (pens 2 to 4), " +
        "and a cross-hatch of 0 and 90 (pen 5). All at the same power and speed. Line work runs after the fill, left to right, so dad's timer readings are the end of each square. " +
        "" +
        $"The job always runs at {Dpi} DPI and the spacing is snapped to whole pixels (at least 1), so rounding cannot make stripes: the default 0.1 mm becomes {SpacingPixels(0.1)} pixels, {Length.Millimetres(SpacingPixels(0.1), Dpi):0.0000} mm. Not run on the laser.",
        false,
        [
            new ExperimentParameter("power", "Power of every square", ParameterUnit.Power, [25], 1, 100),
            new ExperimentParameter("speed", "Speed of every square", ParameterUnit.Speed, [50], 1, 90),
            new ExperimentParameter("spacingMm", "Distance between the lines", ParameterUnit.Millimetres, [0.1], 0.05, 0.5),
        ],
        [
            new ExperimentStep(
                "Fill and lines at angles",
                FillSettingsText.Wood,
                FillSettingsText.SetUp(1, timed: true),
                [
                    "Keep the timer running. Write down the time on it as the head finishes each square, from the left.",
                    "A row of five squares. The first is an ordinary fill. The other four are drawn with many close lines: at three different angles, and the last one with two sets of lines crossing.",
                    "When the head stops, stop the timer.",
                    "Compare the squares: is each one even, with no stripes or gaps? Which is darkest? Tell Chris what you see on each, and the times you wrote down.",
                ],
                Build,
                FillSettingsText.IfFire,
                "The four line squares are line work, so they run after the fill, left to right. Timer readings are the end of the fill, then of each line square. Compare evenness, darkness and time."),
        ])
    {
        Version = 2,
    };

    /// <summary>The line spacing in whole pixels at the job DPI, never less than one.</summary>
    private static int SpacingPixels(double spacingMm) => Math.Max(1, (int)Math.Round(Length.Pixels(spacingMm, Dpi)));

    private static LaserJob Build(ExperimentContext context)
    {
        double power = context.Values.One("power"), speed = context.Values.One("speed");
        Configuration.LaserSettings settings = context.Settings.WithDpi(Dpi);
        double spacing = SpacingPixels(context.Values.One("spacingMm"));
        double step = SquareMm + GapMm;
        double widthMm = 5 * SquareMm + 4 * GapMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(context, widthMm, SquareMm);

        List<PenWork> pens = [ExperimentShapes.FillSquare(settings, "Fill", power, speed, corner.X, corner.Y, SquareMm)];
        for (int i = 0; i < Angles.Length; i++)
        {
            pens.Add(HatchedSquare(settings, $"Lines {Angles[i]}", power, speed, corner.X + (i + 1) * step, corner.Y, spacing, Angles[i]));
        }
        pens.Add(HatchedSquare(settings, "Cross-hatch", power, speed, corner.X + 4 * step, corner.Y, spacing, 0, 90));

        return JobBuilder.Build(settings, Self.Value.JobName(1, "Angles"), pens, [], allowMove: false);
    }

    private static PenWork HatchedSquare(Configuration.LaserSettings settings, string name, double power, double speed,
                                         double leftMm, double topMm, double spacing, params double[] angles)
    {
        PenWork pen = new() { Name = name, Detail = "Line", Power = power, Speed = speed };
        List<Point2> square = ExperimentShapes.Rectangle(settings, leftMm, topMm, SquareMm, SquareMm);
        foreach (double angle in angles) pen.Cuts.AddRange(Hatch.Lines(square, angle, spacing));
        return pen;
    }
}
