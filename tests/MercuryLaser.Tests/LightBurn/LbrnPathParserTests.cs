using System.Globalization;
using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;

namespace MercuryLaser.Tests.LightBurn;

public class LbrnPathParserTests
{
    [Fact]
    public void ParseVertices_reads_corners()
    {
        // Taken from a real LightBurn 2.2 file.
        List<LbrnVertex> vertices = LbrnPathParser.ParseVertices(
            "V12.697354 266.70264c0x1c1x1V38.158207 266.70264c0x1c1x1");

        Assert.Equal(2, vertices.Count);
        Assert.Equal(new LbrnVertex(new Point2(12.697354, 266.70264), new Point2(1, 0), new Point2(1, 0)), vertices[0]);
        Assert.Equal(new Point2(38.158207, 266.70264), vertices[1].Position);
    }

    [Fact]
    public void ParseVertices_reads_curve_handles_on_either_side()
    {
        // Also from the real file: first point has only an arriving handle, second only a leaving one.
        List<LbrnVertex> vertices = LbrnPathParser.ParseVertices(
            "V76.514854 149.93938c0x1c1x76.55719c1y148.6244V78.975479 149.93938c0x79.062798c0y149.25941c1x1");

        Assert.Equal(new Point2(76.55719, 148.6244), vertices[0].HandleIn);
        Assert.Equal(new Point2(79.062798, 149.25941), vertices[1].HandleOut);
    }

    [Fact]
    public void ParseVertices_reads_a_missing_number_as_zero()
    {
        // LightBurn 2.2.02 rewrote c1x0c1y40 as c1y40.
        LbrnVertex vertex = Assert.Single(LbrnPathParser.ParseVertices("V40 20c0x55c1y40"));

        Assert.Equal(new Point2(55, 0), vertex.HandleOut);
        Assert.Equal(new Point2(0, 40), vertex.HandleIn);
    }

    [Fact]
    public void ParseVertices_reads_a_missing_handle_as_one_at_zero()
    {
        // LightBurn 2.2.02 saved handles at (0, 0) as nothing at all.
        LbrnVertex vertex = Assert.Single(LbrnPathParser.ParseVertices("V40 20"));

        Assert.Equal(new Point2(0, 0), vertex.HandleOut);
        Assert.Equal(new Point2(0, 0), vertex.HandleIn);
    }

    [Fact]
    public void ParseVertices_reads_negative_and_exponent_numbers()
    {
        List<LbrnVertex> vertices = LbrnPathParser.ParseVertices("V-1.5 2e1c0x-3c0y.5c1x1");

        Assert.Equal(new Point2(-1.5, 20), vertices[0].Position);
        Assert.Equal(new Point2(-3, 0.5), vertices[0].HandleOut);
    }

    [Fact]
    public void ParseVertices_of_nothing_is_empty()
    {
        Assert.Empty(LbrnPathParser.ParseVertices("  "));
    }

    [Fact]
    public void ParsePrimitives_expands_LineClosed_to_a_loop_through_every_point()
    {
        Assert.Equal(
            new List<LbrnPrimitive> { new('L', 0, 1), new('L', 1, 2), new('L', 2, 3), new('L', 3, 0) },
            LbrnPathParser.ParsePrimitives("LineClosed", vertexCount: 4));
    }

    [Fact]
    public void ParsePrimitives_expands_LineOpen_without_closing()
    {
        Assert.Equal(
            new List<LbrnPrimitive> { new('L', 0, 1), new('L', 1, 2) },
            LbrnPathParser.ParsePrimitives("LineOpen", vertexCount: 3));
    }

    [Fact]
    public void The_same_shorthand_expands_differently_for_a_different_point_count()
    {
        Assert.Equal(4, LbrnPathParser.ParsePrimitives("LineClosed", 4).Count);
        Assert.Equal(12, LbrnPathParser.ParsePrimitives("LineClosed", 12).Count);
    }

    [Fact]
    public void ParsePrimitives_reads_explicit_lines_and_curves()
    {
        List<LbrnPrimitive> primitives = LbrnPathParser.ParsePrimitives("L0 1B1 2B2 3L3 0", vertexCount: 4);

        Assert.Equal(
            new List<LbrnPrimitive> { new('L', 0, 1), new('B', 1, 2), new('B', 2, 3), new('L', 3, 0) },
            primitives);
        Assert.False(primitives[0].IsCurve);
        Assert.True(primitives[1].IsCurve);
    }

    [Fact]
    public void Number_does_not_depend_on_the_computers_language()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo commaDecimals = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        commaDecimals.NumberFormat.NumberDecimalSeparator = ",";      // what German and most of Europe use
        commaDecimals.NumberFormat.NumberGroupSeparator = ".";
        try
        {
            CultureInfo.CurrentCulture = commaDecimals;

            Assert.Equal(1.5, LbrnPathParser.Number("1.5"));
            Assert.Equal(-20.0, LbrnPathParser.Number("-2e1"));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
