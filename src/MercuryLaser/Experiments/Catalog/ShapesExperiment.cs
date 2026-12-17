using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Experiment 22: does the laser know HP-GL shape commands? One step per command: a control
/// square, the same shape drawn as short straight lines, then the shape command itself.
/// </summary>
public static class ShapesExperiment
{
    private const double GapMm = 10;
    private const double PieceMm = 1;                                   // the short lines of the comparison shape
    private static readonly Lazy<Experiment> Self = new(Create);

    private static readonly ProbeShape[] Shapes =
    [
        new(ShapeProbe.Circle, "Circle", "A circle", "circle", "PD;CI<r>; (circle round the head)"),
        new(ShapeProbe.ArcAbsolute, "ArcAbs", "Quarter circle, way 1", "quarter circle", "PD;AA<X+r>,<Y>,90; (arc round an absolute centre)"),
        new(ShapeProbe.ArcRelative, "ArcRel", "Quarter circle, way 2", "quarter circle", "PD;AR<r>,0,90; (arc round a centre measured from the head)"),
        new(ShapeProbe.RectangleAbsolute, "RectAbs", "Small square, way 1", "small square", "EA<X+r>,<Y+r>; (square outline to an absolute corner, no PD)"),
        new(ShapeProbe.RectangleRelative, "RectRel", "Small square, way 2", "small square", "ER<r>,<r>; (square outline to a corner measured from the head, no PD)"),
        new(ShapeProbe.Wedge, "Wedge", "Pie slice", "pie slice", "PD;EW<r>,0,90; (quarter wedge round the head)"),
        new(ShapeProbe.BezierAbsolute, "CurveAbs", "Quarter circle, way 3", "quarter circle", "PD;BZ...; (one cubic curve, absolute control points)"),
        new(ShapeProbe.BezierRelative, "CurveRel", "Quarter circle, way 4", "quarter circle", "PD;BR...; (one cubic curve, control points from the head)"),
    ];

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        22, ExperimentGroup.OnlyWhenChrisAsks, "Does the laser know shapes?",
        "The Mercury's command table in the driver has only straight moves; HP-GL has shape commands (JobWriter.Probe). One step per command. " +
        "Each job: a sizeMm control square (pen 1), then the shape the command should draw as about 1 mm straight lines, then the command itself, " +
        "size r = sizeMm / 2 (circle radius, arc and wedge radius, square side). The comparison assumes angles turn from +X toward +Y (toward the front), " +
        "so the arcs and curves end r right and r toward the back and the wedge opens toward the front; a mirror image of it means the other convention, not a failure. " +
        "The probe keeps 2r clear to its right (a misread arc can reach that far) and r on every other side. " +
        "After the shape the writer returns with PU;PA<X>,<Y>;PR;, and that PA return after a probe is unseen. So the probe comes last, " +
        "with no park after it: if the laser ignores the return, nothing else is offset.",
        true,
        [
            new ExperimentParameter("power", "Power of every line", ParameterUnit.Power, [15], 1, 100),
            new ExperimentParameter("speed", "Speed of every line", ParameterUnit.Speed, [10], 1, 90),
            new ExperimentParameter("sizeMm", "Side of the control square; the shapes are half of it", ParameterUnit.Millimetres, [20], 6, 40),
        ],
        Shapes.Select((shape, i) => Step(shape, i + 1)).ToList());

    private static ExperimentStep Step(ProbeShape shape, int number)
    {
        List<string> setUp = [];
        if (number == 1) setUp.Add(ChrisAsksText.OnlyWhenAsked);
        setUp.Add(FillSettingsText.UntriedText);
        setUp.Add(number == 1
            ? "Put a piece of cardboard on the table at the front left."
            : "Put a new piece of cardboard on the table at the front left, or move the last one so a clean part is at the front left.");
        setUp.Add(ChrisAsksText.Number(number, "cardboard"));

        return new ExperimentStep(
            $"Shape {number} of {Shapes.Length}: {shape.Title.ToLowerInvariant()}",
            ChrisAsksText.Cardboard,
            setUp,
            [
                $"First a square outline is drawn on the left. Then, in the middle, a {shape.Name} made of many short straight lines.",
                $"Then the laser tries to draw a {shape.Name} on the right in one go. Watch that part closely.",
                $"Tell Chris what the right-hand part did: a smooth {shape.Name}, a different shape, nothing at all, or a message on the panel. Write down any message exactly.",
            ],
            context => Build(context, shape, number),
            ["If the panel shows an error or the head stops, switch the laser off and on, tell Chris, then go to the next step."],
            $"Probe: {shape.Command}.");
    }

    private static LaserJob Build(ExperimentContext context, ProbeShape shape, int number)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        double power = context.Values.One("power"), speed = context.Values.One("speed"), size = context.Values.One("sizeMm");
        double r = size / 2;

        // Left to right: the control square, the comparison shape in a 2r box round its start,
        // then the probe with r clear on its left, top and bottom and 2r on its right.
        double width = size + GapMm + 2 * r + GapMm + 3 * r;
        Point2 corner = ExperimentLayout.FrontLeftMm(settings, width, size);
        double centreY = corner.Y + r;
        Point2 comparisonStart = new(corner.X + size + GapMm + r, centreY);
        Point2 probeStart = new(comparisonStart.X + r + GapMm + r, centreY);
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, probeStart.X + 2 * r, corner.Y + size);

        List<Point2> square = WriterJob.Square(corner.X, corner.Y, size);
        List<Point2> comparison = Comparison(shape.Probe, comparisonStart, r);

        JobWriter writer = new(dpi, Self.Value.JobName(number, shape.Word), [PenSetting.FromPercent(speed, power)]);
        writer.CutPath(1, WriterJob.Pixels(square, dpi));
        writer.CutPath(1, WriterJob.Pixels(comparison, dpi));
        PixelPoint at = new(WriterJob.Px(probeStart.X, dpi), WriterJob.Px(probeStart.Y, dpi));
        writer.Probe(shape.Probe, 1, at, WriterJob.Px(r, dpi));
        byte[] bytes = writer.Finish(null);                             // nothing after the probe, not even a park

        // The picture shows the probe as the comparison shape would come out there, drawn as HP-GL defines it.
        List<Point2> expected = Comparison(shape.Probe, probeStart, r);
        return WriterJob.Make(settings, bytes,
            [new PenSummary(1, "Lines", "Line", power, speed, 1, $"line 2 path(s), then the {shape.Name} command", null)],
            [WriterJob.Lines(1, square, comparison, expected)],
            $"A {size:0.#} mm control square with its top-left corner at {corner.X:0.#}, {corner.Y:0.#} mm from the laser's home corner, " +
            $"then the {shape.Name} as short lines, then the {shape.Name} command.",
            ["The right-hand shape is a command the old driver never sends. The picture shows it as it should come out, if the laser knows it."]);
    }

    /// <summary>The shape a probe should draw from <paramref name="start"/>, as about 1 mm straight lines in millimetres.</summary>
    private static List<Point2> Comparison(ShapeProbe probe, Point2 start, double r)
    {
        double x = start.X, y = start.Y;
        switch (probe)
        {
            case ShapeProbe.Circle:
                return Arc(new Point2(x, y), r, 0, 360);
            case ShapeProbe.RectangleAbsolute or ShapeProbe.RectangleRelative:
                return Straight([start, new Point2(x + r, y), new Point2(x + r, y + r), new Point2(x, y + r), start]);
            case ShapeProbe.Wedge:
                List<Point2> wedge = Straight([start, new Point2(x + r, y)]);
                wedge.AddRange(Arc(start, r, 0, 90).Skip(1));
                wedge.AddRange(Straight([new Point2(x, y + r), start]).Skip(1));
                return wedge;
            default:
                // Both arcs and both curves: a quarter circle round a centre r to the right, from the start to r right and r toward the back.
                return Arc(new Point2(x + r, y), r, 180, 270);
        }
    }

    /// <summary>
    /// An arc in about 1 mm pieces. Angles in degrees, turning from +X toward +Y, which on the
    /// table is toward the front.
    /// </summary>
    private static List<Point2> Arc(Point2 centre, double r, double fromDegrees, double toDegrees)
    {
        double sweep = (toDegrees - fromDegrees) * Math.PI / 180;
        int pieces = Math.Max(4, (int)Math.Ceiling(Math.Abs(sweep) * r / PieceMm));
        List<Point2> points = [];
        for (int i = 0; i <= pieces; i++)
        {
            double angle = fromDegrees * Math.PI / 180 + sweep * i / pieces;
            points.Add(new Point2(centre.X + r * Math.Cos(angle), centre.Y + r * Math.Sin(angle)));
        }

        return points;
    }

    /// <summary>Straight edges through the given corners, each split into about 1 mm pieces.</summary>
    private static List<Point2> Straight(IReadOnlyList<Point2> corners)
    {
        List<Point2> points = [corners[0]];
        for (int i = 1; i < corners.Count; i++)
        {
            Point2 from = corners[i - 1], to = corners[i];
            double length = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            int pieces = Math.Max(1, (int)Math.Ceiling(length / PieceMm));
            for (int j = 1; j <= pieces; j++)
            {
                double t = (double)j / pieces;
                points.Add(new Point2(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t));
            }
        }

        return points;
    }
}
