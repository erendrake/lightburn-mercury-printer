using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Geometry;

public class CutNestingTests
{
    private static List<Point2> Square(double left, double top, double size) =>
        [new(left, top), new(left + size, top), new(left + size, top + size), new(left, top + size), new(left, top)];

    [Fact]
    public void A_path_is_closed_when_it_ends_where_it_started()
    {
        Assert.True(CutNesting.IsClosed(Square(0, 0, 10)));
        Assert.False(CutNesting.IsClosed([new(0, 0), new(10, 0), new(10, 10)]));
    }

    [Fact]
    public void A_square_inside_another_is_surrounded_and_not_the_other_way()
    {
        List<Point2> outer = Square(0, 0, 100), inner = Square(40, 40, 10);

        Assert.True(CutNesting.Surrounds(outer, inner));
        Assert.False(CutNesting.Surrounds(inner, outer));
    }

    [Fact]
    public void An_open_line_inside_an_outline_is_surrounded_but_surrounds_nothing()
    {
        List<Point2> outer = Square(0, 0, 100), line = [new(20, 50), new(80, 50)];

        Assert.True(CutNesting.Surrounds(outer, line));
        Assert.False(CutNesting.Surrounds(line, Square(30, 45, 2)));
    }

    [Fact]
    public void Shapes_that_cross_or_match_surround_neither_one()
    {
        Assert.False(CutNesting.Surrounds(Square(0, 0, 100), Square(50, 50, 100)));
        Assert.False(CutNesting.Surrounds(Square(0, 0, 100), Square(0, 0, 100)));
    }

    [Fact]
    public void A_shape_touching_the_outline_from_inside_still_counts_as_inside()
    {
        // A tab whose left edge lies on the outline's left edge.
        List<Point2> tab = [new(0, 40), new(10, 40), new(10, 50), new(10, 60), new(0, 60), new(0, 40)];

        Assert.True(CutNesting.Surrounds(Square(0, 0, 100), tab));
    }

    [Fact]
    public void Depth_counts_every_outline_around_a_path()
    {
        IReadOnlyList<Point2>[] paths = [Square(0, 0, 100), Square(10, 10, 80), Square(40, 40, 5), Square(200, 0, 10)];

        Assert.Equal([0, 1, 2, 0], CutNesting.Depths(paths));
    }
}
