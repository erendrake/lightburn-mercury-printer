using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;

namespace MercuryLaser.Tests.LightBurn;

public class LbrnOutlinesTests
{
    private static readonly Affine MoveTo100x50 = new(1, 0, 0, 1, 100, 50);

    private static double Distance(Point2 a, Point2 b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    [Fact]
    public void Rect_is_centred_on_its_position()
    {
        Subpath outline = LbrnOutlines.Rect(width: 40, height: 20, cornerRadius: 0, MoveTo100x50);

        Assert.True(outline.Closed);
        Assert.Equal(
            new List<Point2> { new(80, 40), new(120, 40), new(120, 60), new(80, 60), new(80, 40) },
            outline.Points);
    }

    [Fact]
    public void Rounded_rect_stays_inside_the_plain_one_and_cuts_the_corners()
    {
        Subpath outline = LbrnOutlines.Rect(40, 20, cornerRadius: 5, MoveTo100x50);

        Assert.True(outline.Closed);
        Assert.Equal(outline.Points[0], outline.Points[^1]);
        Assert.All(outline.Points, p =>
        {
            Assert.InRange(p.X, 80 - 1e-9, 120 + 1e-9);
            Assert.InRange(p.Y, 40 - 1e-9, 60 + 1e-9);
        });
        Assert.DoesNotContain(outline.Points, p => Distance(p, new Point2(80, 40)) < 1);
        Assert.Contains(outline.Points, p => Distance(p, new Point2(120, 45)) < 1e-9);     // where a corner meets the right edge
        Assert.Contains(outline.Points, p => Distance(p, new Point2(120, 55)) < 1e-9);
    }

    [Fact]
    public void Rounded_corners_are_made_of_pieces_no_longer_than_the_curve_step()
    {
        Subpath outline = LbrnOutlines.Rect(40, 20, cornerRadius: 5, MoveTo100x50);

        // Points on a corner arc are exactly 5 mm from that corner's center.
        Point2 center = new(115, 45);
        List<Point2> arc = outline.Points
            .Where(p => Math.Abs(Distance(p, center) - 5) < 1e-9 && p.X >= 115 && p.Y <= 45)
            .Distinct().ToList();                           // the outline's closing point repeats its first

        Assert.True(arc.Count > 10);
        for (int i = 1; i < arc.Count; i++)
        {
            Assert.InRange(Distance(arc[i - 1], arc[i]), 0, LbrnOutlines.CurveStepMm);
        }
    }

    [Fact]
    public void A_corner_radius_larger_than_the_shape_is_limited_to_half_its_short_side()
    {
        Subpath outline = LbrnOutlines.Rect(40, 20, cornerRadius: 500, MoveTo100x50);

        Assert.All(outline.Points, p =>
        {
            Assert.InRange(p.X, 80 - 1e-9, 120 + 1e-9);
            Assert.InRange(p.Y, 40 - 1e-9, 60 + 1e-9);
        });
    }

    [Fact]
    public void A_negative_corner_radius_scoops_the_corners_out()
    {
        Subpath outline = LbrnOutlines.Rect(34, 24, -7, Affine.Identity);

        Assert.All(outline.Points, p =>
        {
            Assert.InRange(Math.Abs(p.X), 0, 17 + 1e-9);
            Assert.InRange(Math.Abs(p.Y), 0, 12 + 1e-9);
            double toCorner = Math.Sqrt(Math.Pow(17 - Math.Abs(p.X), 2) + Math.Pow(12 - Math.Abs(p.Y), 2));
            Assert.Equal(7, toCorner, 9);
        });
        Assert.Equal(outline.Points[0], outline.Points[^1]);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void A_polygon_has_a_flat_side_at_the_high_Y_end(int sides)
    {
        Subpath outline = LbrnOutlines.Polygon(sides, 17, 17, Affine.Identity);

        Assert.Equal(sides + 1, outline.Points.Count);
        Assert.All(outline.Points, p => Assert.Equal(17, Math.Sqrt(p.X * p.X + p.Y * p.Y), 9));
        double top = outline.Points.Max(p => p.Y);
        Assert.Equal(2, outline.Points.Take(sides).Count(p => Math.Abs(p.Y - top) < 1e-9));
    }

    [Fact]
    public void Ellipse_points_all_lie_on_the_ellipse()
    {
        Subpath outline = LbrnOutlines.Ellipse(radiusX: 30, radiusY: 10, MoveTo100x50);

        Assert.True(outline.Closed);
        Assert.Equal(outline.Points[0], outline.Points[^1]);
        Assert.All(outline.Points, p =>
        {
            double onEllipse = Math.Pow((p.X - 100) / 30, 2) + Math.Pow((p.Y - 50) / 10, 2);
            Assert.Equal(1.0, onEllipse, 9);
        });
    }

    [Fact]
    public void A_small_circle_still_gets_enough_points_to_look_round()
    {
        Subpath outline = LbrnOutlines.Ellipse(0.2, 0.2, Affine.Identity);

        Assert.Equal(25, outline.Points.Count);         // 24 pieces, back to the start
    }

    [Fact]
    public void AppendCurve_ends_at_the_end_point_and_passes_through_the_curves_middle()
    {
        Subpath outline = new();
        Point2 start = new(0, 0), end = new(10, 10);
        outline.Points.Add(start);
        LbrnOutlines.AppendCurve(outline, start, new Point2(0, 10), new Point2(10, 0), end);

        Assert.Equal(end, outline.Points[^1]);
        // The middle of a cubic is (start + 3*c1 + 3*c2 + end) / 8 = (5, 5).
        Assert.Contains(outline.Points, p => Distance(p, new Point2(5, 5)) < 1e-9);
        for (int i = 1; i < outline.Points.Count; i++)
        {
            Assert.InRange(Distance(outline.Points[i - 1], outline.Points[i]), 0, LbrnOutlines.CurveStepMm);
        }
    }

    [Fact]
    public void AppendCurve_with_controls_on_the_line_is_a_straight_line()
    {
        Subpath outline = new();
        outline.Points.Add(new Point2(0, 0));
        LbrnOutlines.AppendCurve(outline, new Point2(0, 0), new Point2(0, 0), new Point2(10, 0), new Point2(10, 0));

        Assert.All(outline.Points, p => Assert.Equal(0.0, p.Y, 12));
    }
}
