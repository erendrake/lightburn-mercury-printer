using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>Builds straight-segment outlines for LightBurn's shape kinds.</summary>
internal static class LbrnOutlines
{
    /// <summary>Longest straight piece used when flattening a curve, in millimetres.</summary>
    public const double CurveStepMm = 0.15;

    /// <summary>
    /// A rectangle centred on its own origin, as LightBurn stores it. A positive corner radius rounds
    /// the corners, a negative one scoops them out.
    /// </summary>
    public static Subpath Rect(double width, double height, double cornerRadius, Affine transform)
    {
        double halfW = width / 2, halfH = height / 2;
        double r = Math.Min(Math.Abs(cornerRadius), Math.Min(halfW, halfH));
        Subpath outline = new() { Closed = true };
        if (r <= 0)
        {
            Point2[] corners = [(-halfW, -halfH), (halfW, -halfH), (halfW, halfH), (-halfW, halfH), (-halfW, -halfH)];
            foreach (Point2 corner in corners) outline.Points.Add(transform.Apply(corner));
            return outline;
        }

        // Four quarter circles, joined by the straight edges. A scooped corner's circle sits on the
        // corner itself and runs the other way round.
        bool scooped = cornerRadius < 0;
        double inset = scooped ? 0 : r;
        (double CenterX, double CenterY, double StartDegrees)[] arcs =
        [
            (halfW - inset, -halfH + inset, -90), (halfW - inset, halfH - inset, 0),
            (-halfW + inset, halfH - inset, 90), (-halfW + inset, -halfH + inset, 180),
        ];
        int steps = Math.Clamp((int)Math.Ceiling(Math.PI / 2 * r / CurveStepMm), 3, 200);
        foreach ((double centerX, double centerY, double startDegrees) in arcs)
            for (int k = 0; k <= steps; k++)
            {
                double degrees = scooped ? startDegrees + 270 - 90.0 * k / steps : startDegrees + 90.0 * k / steps;
                double angle = degrees * Math.PI / 180;
                outline.Points.Add(transform.Apply(centerX + r * Math.Cos(angle), centerY + r * Math.Sin(angle)));
            }
        outline.Points.Add(outline.Points[0]);
        return outline;
    }

    /// <summary>An ellipse centred on its own origin.</summary>
    public static Subpath Ellipse(double radiusX, double radiusY, Affine transform)
    {
        Subpath outline = new() { Closed = true };
        int steps = Math.Clamp((int)Math.Ceiling(2 * Math.PI * Math.Max(radiusX, radiusY) / CurveStepMm), 24, 2000);
        for (int k = 0; k <= steps; k++)
        {
            double angle = 2 * Math.PI * (k % steps) / steps;
            outline.Points.Add(transform.Apply(radiusX * Math.Cos(angle), radiusY * Math.Sin(angle)));
        }
        return outline;
    }

    /// <summary>
    /// A regular polygon centred on its own origin. The first corner is at the low-Y end, as seen on a
    /// pentagon LightBurn drew; no other number of sides has been compared yet.
    /// </summary>
    public static Subpath Polygon(int sides, double radiusX, double radiusY, Affine transform)
    {
        Subpath outline = new() { Closed = true };
        for (int k = 0; k <= sides; k++)
        {
            double angle = 2 * Math.PI * (k % sides) / sides - Math.PI / 2;
            outline.Points.Add(transform.Apply(radiusX * Math.Cos(angle), radiusY * Math.Sin(angle)));
        }
        return outline;
    }

    /// <summary>
    /// Appends a cubic Bezier from <paramref name="start"/> to <paramref name="end"/> as short
    /// straight pieces. The start point is assumed to be in the outline already.
    /// </summary>
    public static void AppendCurve(Subpath outline, Point2 start, Point2 control1, Point2 control2, Point2 end)
    {
        double length = Distance(start, control1) + Distance(control1, control2) + Distance(control2, end);
        int steps = Math.Clamp((int)Math.Ceiling(length / CurveStepMm), 2, 500);
        for (int k = 1; k <= steps; k++)
        {
            double t = (double)k / steps, m = 1 - t;
            outline.Points.Add(new Point2(
                m * m * m * start.X + 3 * m * m * t * control1.X + 3 * m * t * t * control2.X + t * t * t * end.X,
                m * m * m * start.Y + 3 * m * m * t * control1.Y + 3 * m * t * t * control2.Y + t * t * t * end.Y));
        }
    }

    private static double Distance(Point2 a, Point2 b) =>
        Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
}
