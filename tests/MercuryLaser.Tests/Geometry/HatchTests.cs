using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Geometry;

public class HatchTests
{
    private static readonly Point2[] Square = [new(0, 0), new(10, 0), new(10, 10), new(0, 10), new(0, 0)];

    [Fact]
    public void Hatch_at_0_degrees_is_horizontal_lines_spacing_apart()
    {
        List<List<Point2>> lines = Hatch.Lines(Square, 0, 2);

        Assert.Equal(6, lines.Count);                                  // y = 0, 2, ... 10
        for (int i = 0; i < lines.Count; i++)
        {
            Assert.Equal(2, lines[i].Count);
            Assert.Equal(lines[i][0].Y, lines[i][1].Y, 6);
            Assert.Equal(i * 2.0, lines[i][0].Y, 6);
            Assert.Equal(10, Math.Abs(lines[i][1].X - lines[i][0].X), 6);
        }
    }

    [Fact]
    public void Hatch_alternates_direction_so_the_head_zigzags()
    {
        List<List<Point2>> lines = Hatch.Lines(Square, 0, 2);
        for (int i = 0; i < lines.Count; i++)
        {
            bool leftToRight = lines[i][1].X > lines[i][0].X;
            Assert.Equal(i % 2 == 0, leftToRight);
        }
    }

    [Fact]
    public void Hatch_at_90_degrees_is_vertical_lines()
    {
        List<List<Point2>> lines = Hatch.Lines(Square, 90, 2);
        Assert.Equal(6, lines.Count);
        Assert.All(lines, l => Assert.Equal(l[0].X, l[1].X, 6));
        Assert.All(lines, l => Assert.Equal(10, Math.Abs(l[1].Y - l[0].Y), 6));
    }

    [Fact]
    public void Hatch_at_45_degrees_stays_inside_the_square()
    {
        List<List<Point2>> lines = Hatch.Lines(Square, 45, 0.5);

        Assert.True(lines.Count > 20);
        foreach (List<Point2> line in lines)
        {
            foreach (Point2 p in line)
            {
                Assert.InRange(p.X, -1e-6, 10 + 1e-6);
                Assert.InRange(p.Y, -1e-6, 10 + 1e-6);
            }
            double dx = line[1].X - line[0].X, dy = line[1].Y - line[0].Y;
            Assert.Equal(Math.Abs(dx), Math.Abs(dy), 6);               // a diagonal
        }
    }

    [Fact]
    public void Hatch_refuses_a_spacing_of_zero() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Hatch.Lines(Square, 0, 0));

    [Fact]
    public void Hatch_refuses_an_open_outline() =>
        Assert.Throws<ArgumentException>(() => Hatch.Lines([new(0, 0), new(10, 0), new(10, 10), new(0, 10)], 0, 2));
}
