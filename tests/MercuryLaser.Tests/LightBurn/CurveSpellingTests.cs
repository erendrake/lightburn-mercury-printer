using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

/// <summary>
/// The same curve written in different ways must give the same outline. What each way means to
/// LightBurn is checked by <see cref="LightBurnPictureTests"/>, on the drawings LightBurn has saved.
/// </summary>
public class CurveSpellingTests
{
    [Theory]
    [InlineData("a missing y is 0", "V3 30c0x10c1x1V38 30c0x1c1x32", "B0 1", "V3 30c0x10c0y0c1x1c1y0V38 30c0x1c0y0c1x32c1y0", "B0 1")]
    [InlineData("a missing x is 0", "V10 5c0y38V37 10c1y30", "B0 1", "V10 5c0x0c0y38V37 10c1x0c1y30", "B0 1")]
    [InlineData("arriving handle first", "V5 5c1x1c0x5c0y38V37 10c1x20c1y40c0x1", "B0 1", "V5 5c0x5c0y38c1x1V37 10c0x1c1x20c1y40", "B0 1")]
    [InlineData("exponents and a plus", "V5e0 .5e1c0x5c0y3.8e1V+37 1e1c1x2e1c1y40", "B0 1", "V5 5c0x5c0y38V37 10c1x20c1y40", "B0 1")]
    [InlineData("spaces and line breaks", " V5 5c0x5c0y38\n V37 10c1x20c1y40 ", " B0 1 \n", "V5 5c0x5c0y38V37 10c1x20c1y40", "B0 1")]
    [InlineData("handles left out are at zero", "V5 5V35 35", "B0 1", "V5 5c0x0c0y0V35 35c1x0c1y0", "B0 1")]
    [InlineData("a point nobody uses", "V5 5c0x5c0y38V99 99V37 10c1x20c1y40", "B0 2", "V5 5c0x5c0y38V37 10c1x20c1y40", "B0 1")]
    [InlineData("lines ignore handles", "V5 5c0x5c0y40V20 35c0x9c0y9c1x7c1y7V35 10c1x3c1y3", "LineOpen", "V5 5V20 35V35 10", "L0 1L1 2")]
    public void The_same_curve_written_another_way_is_the_same_outline(string what, string vertices, string primitives,
                                                                      string sameVertices, string samePrimitives)
    {
        Subpath one = Read(vertices, primitives), other = Read(sameVertices, samePrimitives);

        Assert.True(one.Points.SequenceEqual(other.Points), what);
        Assert.Equal(other.Closed, one.Closed);
    }

    [Fact]
    public void A_curve_stored_backwards_covers_the_same_ground()
    {
        Subpath forward = Read("V5 8c0x5c0y38V36 20c1x12c1y36", "B0 1");
        Subpath backward = Read("V36 20c0x12c0y36V5 8c1x5c1y38", "B0 1");

        backward.Points.Reverse();
        Assert.Equal(forward.Points.Count, backward.Points.Count);
        Assert.All(forward.Points.Zip(backward.Points), pair =>
        {
            Assert.Equal(pair.First.X, pair.Second.X, 9);
            Assert.Equal(pair.First.Y, pair.Second.Y, 9);
        });
    }

    [Fact]
    public void A_curve_that_starts_and_ends_on_one_point_is_left_out_as_LightBurn_does()
    {
        // LightBurn 2.2.02 keeps the loop in the file but does not draw it. The triangle after it is drawn.
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0),
            LbrnXml.Path(0, "V20 20c0x40c0y40c1y40V20 37V20 3V34 8", "B0 0L0 2L2 3L3 0")));

        Subpath triangle = Assert.Single(Assert.Single(project.Layers).Paths);
        Assert.Equal(new List<Point2> { new(20, 20), new(20, 3), new(34, 8), new(20, 20) }, triangle.Points);
        Assert.True(triangle.Closed);
        Assert.Contains("does not draw", Assert.Single(project.Notes));
    }

    private static Subpath Read(string vertices, string primitives)
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Path(0, vertices, primitives)));
        Assert.Empty(project.Notes);
        return Assert.Single(Assert.Single(project.Layers).Paths);
    }
}
