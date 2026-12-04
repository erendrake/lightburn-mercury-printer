using MercuryLaser.Geometry;
using MercuryLaser.Xps;

namespace MercuryLaser.Tests.Xps;

public class XpsGeometryParserTests
{
    private static List<Subpath> Parse(string data) => XpsGeometryParser.Parse(data, Affine.Identity, out _);

    private static Subpath ParseOne(string data) => Assert.Single(Parse(data));

    [Fact]
    public void Move_and_lines_make_an_outline()
    {
        Subpath outline = ParseOne("M 0,0 L 10,0 L 10,10");

        Assert.Equal(new List<Point2> { new(0, 0), new(10, 0), new(10, 10) }, outline.Points);
        Assert.False(outline.Closed);
    }

    [Fact]
    public void Z_closes_the_outline()
    {
        Assert.True(ParseOne("M 0,0 L 10,0 L 10,10 Z").Closed);
    }

    [Fact]
    public void Extra_pairs_after_a_move_are_lines()
    {
        Assert.Equal(new List<Point2> { new(0, 0), new(10, 0), new(10, 10) }, ParseOne("M0,0 10,0 10,10").Points);
    }

    [Fact]
    public void H_and_V_move_along_one_axis()
    {
        Assert.Equal(new List<Point2> { new(2, 3), new(10, 3), new(10, 7) }, ParseOne("M 2,3 H 10 V 7").Points);
    }

    [Fact]
    public void Lower_case_commands_are_relative_to_the_current_point()
    {
        Assert.Equal(
            new List<Point2> { new(5, 5), new(15, 5), new(15, 15), new(12, 15), new(12, 11) },
            ParseOne("m 5,5 l 10,0 0,10 h -3 v -4").Points);
    }

    [Fact]
    public void Spaces_and_commas_are_interchangeable_and_optional_after_a_letter()
    {
        Assert.Equal(ParseOne("M 0,0 L 10,0 L 10,10").Points, ParseOne("M0 0L10 0,10 10").Points);
    }

    [Fact]
    public void Numbers_may_be_negative_or_use_exponents()
    {
        Assert.Equal(new List<Point2> { new(-1.5, 200), new(0.25, -3) }, ParseOne("M -1.5,2e2 L .25,-3").Points);
    }

    [Fact]
    public void Each_move_starts_a_new_outline()
    {
        List<Subpath> outlines = Parse("M 0,0 L 10,0 Z M 50,50 L 60,50 L 60,60 Z");

        Assert.Equal(2, outlines.Count);
        Assert.Equal(new Point2(50, 50), outlines[1].Points[0]);
        Assert.All(outlines, outline => Assert.True(outline.Closed));
    }

    [Fact]
    public void A_move_with_nothing_after_it_is_dropped()
    {
        Assert.Single(Parse("M 0,0 M 5,5 L 6,6"));
    }

    [Fact]
    public void The_fill_rule_defaults_to_even_odd()
    {
        XpsGeometryParser.Parse("M 0,0 L 1,1", Affine.Identity, out bool evenOdd);

        Assert.True(evenOdd);
    }

    [Theory]
    [InlineData("F0 M 0,0 L 1,1", true)]
    [InlineData("F1 M 0,0 L 1,1", false)]
    [InlineData("F 1 M 0,0 L 1,1", false)]
    public void An_F_prefix_sets_the_fill_rule(string data, bool expectedEvenOdd)
    {
        XpsGeometryParser.Parse(data, Affine.Identity, out bool evenOdd);

        Assert.Equal(expectedEvenOdd, evenOdd);
    }

    [Fact]
    public void A_cubic_curve_ends_at_its_end_point_and_passes_through_its_middle()
    {
        Subpath outline = ParseOne("M 0,0 C 0,10 10,10 10,0");

        Assert.Equal(new Point2(10, 0), outline.Points[^1]);
        Assert.True(outline.Points.Count > 20);
        // The middle of a cubic is (start + 3*c1 + 3*c2 + end) / 8 = (5, 7.5).
        Assert.Contains(outline.Points, p => Math.Abs(p.X - 5) < 1e-9 && Math.Abs(p.Y - 7.5) < 1e-9);
    }

    [Fact]
    public void A_quadratic_curve_ends_at_its_end_point_and_passes_through_its_middle()
    {
        Subpath outline = ParseOne("M 0,0 Q 5,10 10,0");

        Assert.Equal(new Point2(10, 0), outline.Points[^1]);
        // The middle of a quadratic is (start + 2*control + end) / 4 = (5, 5): its highest point.
        Assert.InRange(outline.Points.Max(p => p.Y), 4.99, 5.0);
        Assert.All(outline.Points, p => Assert.InRange(p.X, 0, 10));
    }

    [Fact]
    public void A_smooth_curve_mirrors_the_previous_control_point()
    {
        // The first curve arrives at (10,0) from above; the smooth one must leave downwards.
        Subpath outline = ParseOne("M 0,0 C 0,10 10,10 10,0 S 20,-10 20,0");

        Assert.Equal(new Point2(20, 0), outline.Points[^1]);
        Assert.Contains(outline.Points, p => p.X > 10 && p.X < 12 && p.Y < 0);
    }

    [Fact]
    public void Curves_are_flattened_more_finely_when_the_transform_enlarges_them()
    {
        int plain = XpsGeometryParser.Parse("M 0,0 C 0,10 10,10 10,0", Affine.Identity, out _)[0].Points.Count;
        int enlarged = XpsGeometryParser.Parse("M 0,0 C 0,10 10,10 10,0", new Affine(4, 0, 0, 4, 0, 0), out _)[0].Points.Count;

        Assert.True(enlarged > 3 * plain);
    }

    [Fact]
    public void The_transform_is_applied_to_every_point()
    {
        List<Subpath> outlines = XpsGeometryParser.Parse("M 1,2 L 3,4", new Affine(2, 0, 0, 2, 100, 200), out _);

        Assert.Equal(new List<Point2> { new(102, 204), new(106, 208) }, outlines[0].Points);
    }

    [Fact]
    public void Arcs_are_refused_rather_than_drawn_wrong()
    {
        Assert.Throws<NotSupportedException>(() => Parse("M 0,0 A 5,5 0 0 1 10,0"));
    }

    [Fact]
    public void A_damaged_outline_is_reported()
    {
        Assert.Throws<InvalidDataException>(() => Parse("M 0,0 L 10,"));
    }

    [Fact]
    public void An_unknown_command_is_reported()
    {
        Assert.Throws<InvalidDataException>(() => Parse("M 0,0 X 1,1"));
    }
}
