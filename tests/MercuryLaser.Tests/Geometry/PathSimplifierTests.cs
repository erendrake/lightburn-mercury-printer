using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Geometry;

public class PathSimplifierTests
{
    private static List<PixelPoint> Simplify(params PixelPoint[] points) => PathSimplifier.Simplify(points);

    [Fact]
    public void Points_along_one_straight_line_are_merged()
    {
        Assert.Equal(
            new List<PixelPoint> { new(0, 0), new(30, 0) },
            Simplify((0, 0), (10, 0), (20, 0), (30, 0)));
    }

    [Fact]
    public void Points_along_a_diagonal_are_merged()
    {
        Assert.Equal(
            new List<PixelPoint> { new(0, 0), new(9, 6) },
            Simplify((0, 0), (3, 2), (6, 4), (9, 6)));
    }

    [Fact]
    public void Corners_are_kept()
    {
        List<PixelPoint> square = [new(0, 0), new(10, 0), new(10, 10), new(0, 10), new(0, 0)];

        Assert.Equal(square, PathSimplifier.Simplify(square));
    }

    [Fact]
    public void Repeated_points_are_dropped()
    {
        Assert.Equal(
            new List<PixelPoint> { new(0, 0), new(10, 0), new(10, 10) },
            Simplify((0, 0), (0, 0), (10, 0), (10, 0), (10, 10)));
    }

    [Fact]
    public void Doubling_back_along_the_same_line_is_kept()
    {
        // Out to 20 and back to 5 is two cuts, not one cut to 5.
        Assert.Equal(
            new List<PixelPoint> { new(0, 0), new(20, 0), new(5, 0) },
            Simplify((0, 0), (20, 0), (5, 0)));
    }

    [Fact]
    public void A_slight_bend_is_kept()
    {
        Assert.Equal(3, Simplify((0, 0), (100, 0), (200, 1)).Count);
    }

    [Fact]
    public void A_rounded_corner_keeps_its_shape_but_loses_the_points_on_its_straight_edges()
    {
        List<PixelPoint> simplified = Simplify((0, 0), (5, 0), (10, 0), (13, 1), (15, 3), (16, 6), (16, 10), (16, 20));

        Assert.Equal(
            new List<PixelPoint> { new(0, 0), new(10, 0), new(13, 1), new(15, 3), new(16, 6), new(16, 20) },
            simplified);
    }

    [Theory]
    [InlineData(5, 40)]
    [InlineData(25, 100)]
    public void A_finely_chopped_circle_gets_far_fewer_pieces_and_stays_within_the_tolerance(double radius, int most)
    {
        int steps = (int)(2 * Math.PI * radius / 0.15);
        List<Point2> circle = [.. Enumerable.Range(0, steps + 1).Select(k => 2 * Math.PI * (k % steps) / steps)
            .Select(angle => new Point2(radius * Math.Cos(angle), radius * Math.Sin(angle)))];

        List<Point2> straightened = PathSimplifier.Straighten(circle, 0.03);

        Assert.InRange(straightened.Count, 10, most);
        Assert.Equal(circle[0], straightened[0]);
        Assert.Equal(circle[^1], straightened[^1]);
        // The middle of a piece is where it is farthest inside the circle.
        Assert.All(straightened.Zip(straightened.Skip(1)), piece =>
        {
            double x = (piece.First.X + piece.Second.X) / 2, y = (piece.First.Y + piece.Second.Y) / 2;
            Assert.InRange(radius - Math.Sqrt(x * x + y * y), 0, 0.031);
        });
    }

    [Fact]
    public void Straightening_keeps_corners_and_a_path_that_doubles_back()
    {
        List<Point2> square = [new(0, 0), new(10, 0), new(10, 10), new(0, 10), new(0, 0)];
        List<Point2> outAndBack = [new(0, 0), new(20, 0), new(5, 0)];

        Assert.Equal(square, PathSimplifier.Straighten(square, 0.03));
        Assert.Equal(outAndBack, PathSimplifier.Straighten(outAndBack, 0.03));
    }

    [Fact]
    public void A_loop_smaller_than_the_tolerance_does_not_vanish()
    {
        List<Point2> speck = [new(0, 0), new(0.01, 0), new(0.01, 0.01), new(0, 0)];

        Assert.Contains(new Point2(0.01, 0.01), PathSimplifier.Straighten(speck, 0.03));
    }

    [Fact]
    public void Short_inputs_are_returned_as_they_are()
    {
        Assert.Empty(Simplify());
        Assert.Single(Simplify((4, 4)));
        Assert.Equal(2, Simplify((4, 4), (8, 4)).Count);
    }
}
