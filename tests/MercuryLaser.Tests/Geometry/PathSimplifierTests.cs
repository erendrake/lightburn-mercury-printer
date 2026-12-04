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

    [Fact]
    public void Short_inputs_are_returned_as_they_are()
    {
        Assert.Empty(Simplify());
        Assert.Single(Simplify((4, 4)));
        Assert.Equal(2, Simplify((4, 4), (8, 4)).Count);
    }
}
