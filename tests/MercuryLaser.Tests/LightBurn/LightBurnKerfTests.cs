using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

/// <summary>LightBurn's Kerf Offset, checked on where the laser would cut.</summary>
public class LightBurnKerfTests
{
    private const double PxPerMm = 500 / 25.4;

    private static string Line(double kerf) =>
        LbrnXml.Layer(0, extra: FormattableString.Invariant($"<kerf Value=\"{kerf}\"/>"));

    private static LaserJob Convert(params string[] elements) =>
        LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(LbrnXml.Project(elements)), "Test");

    /// <summary>The width in millimetres of each separate cut outline, smallest first.</summary>
    private static List<double> Widths(LaserJob job)
    {
        List<List<int>> outlines = [];
        PixelPoint? end = null;
        foreach (CutSegment cut in JobDecoder.Decode(job.Bytes).Cuts)
        {
            if (end != cut.From) outlines.Add([cut.From.X]);
            outlines[^1].Add(cut.To.X);
            end = cut.To;
        }
        return outlines.Select(xs => (xs.Max() - xs.Min()) / PxPerMm).Order().ToList();
    }

    private static void AssertWidths(LaserJob job, params double[] expected)
    {
        List<double> widths = Widths(job);
        Assert.Equal(expected.Length, widths.Count);
        // Each side is rounded to a pixel, so a width may be off by one pixel.
        for (int i = 0; i < expected.Length; i++) Assert.InRange(widths[i], expected[i] - 0.06, expected[i] + 0.06);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(0.5, 21)]
    [InlineData(-0.5, 19)]
    public void The_cut_moves_by_the_kerf_on_every_side(double kerf, double width) =>
        AssertWidths(Convert(Line(kerf), LbrnXml.Square(0, 100, 100, 20)), width);

    [Fact]
    public void A_square_keeps_its_sharp_corners()
    {
        LaserJob job = Convert(Line(0.5), LbrnXml.Square(0, 100, 100, 20));

        Assert.Equal(4, JobDecoder.Decode(job.Bytes).Cuts.Count);
    }

    [Fact]
    public void The_direction_a_shape_was_drawn_in_does_not_matter()
    {
        string clockwise = LbrnXml.Path(0, LbrnXml.Corners((100, 100), (100, 120), (120, 120), (120, 100)), "LineClosed");

        AssertWidths(Convert(Line(0.5), clockwise), 21);
    }

    [Fact]
    public void Holes_move_the_other_way_and_a_part_inside_a_hole_moves_outward_again()
    {
        LaserJob job = Convert(Line(0.5), LbrnXml.Square(0, 100, 100, 40), LbrnXml.Square(0, 110, 110, 20),
                               LbrnXml.Square(0, 115, 115, 10));

        AssertWidths(job, 11, 19, 41);
    }

    [Fact]
    public void Curves_move_too() =>
        AssertWidths(Convert(Line(0.5), LbrnXml.Ellipse(0, 10, 10, 100, 100)), 21);

    [Fact]
    public void Shapes_side_by_side_stay_separate_cuts_even_when_the_kerf_makes_them_overlap() =>
        AssertWidths(Convert(Line(0.5), LbrnXml.Square(0, 100, 100, 20), LbrnXml.Square(0, 120.2, 100, 20)), 21, 21);

    [Fact]
    public void Both_halves_of_a_figure_eight_are_moved_and_it_says_so()
    {
        string bowTie = LbrnXml.Path(0, LbrnXml.Corners((100, 100), (120, 120), (120, 100), (100, 120)), "LineClosed");

        LaserJob job = Convert(Line(0.5), bowTie);
        List<CutSegment> cuts = JobDecoder.Decode(job.Bytes).Cuts;

        Assert.InRange((cuts.Max(c => c.From.X) - cuts.Min(c => c.From.X)) / PxPerMm, 20.94, 21.06);
        Assert.Contains(job.Warnings, w => w.Contains("cross over themselves"));
    }

    [Fact]
    public void An_open_shape_stays_on_the_drawn_line_and_says_so()
    {
        LaserJob job = Convert(Line(0.5), LbrnXml.Path(0, LbrnXml.Corners((100, 100), (120, 100)), "L0 1"));

        AssertWidths(job, 20);
        Assert.Contains(job.Warnings, w => w.Contains("1 open shape(s)"));
    }

    [Fact]
    public void A_hole_too_small_for_the_kerf_is_skipped_and_says_so()
    {
        LaserJob job = Convert(Line(0.5), LbrnXml.Square(0, 100, 100, 20), LbrnXml.Square(0, 110, 110, 0.8));

        AssertWidths(job, 21);
        Assert.Contains(job.Warnings, w => w.Contains("1 shape(s) are too small"));
    }

    [Fact]
    public void A_kerf_finer_than_a_laser_step_says_so()
    {
        Assert.Contains(Convert(Line(0.03), LbrnXml.Square(0, 100, 100, 20)).Warnings, w => w.Contains("smaller than one step"));
        Assert.Empty(Convert(Line(0.1), LbrnXml.Square(0, 100, 100, 20)).Warnings);
    }

    [Fact]
    public void The_report_says_what_kerf_was_used() =>
        Assert.Contains("Kerf offset: C00 0.1 mm outward", Convert(Line(0.1), LbrnXml.Square(0, 100, 100, 20)).Report);

    [Fact]
    public void Kerf_on_a_Fill_layer_is_not_used_and_says_so()
    {
        string square = LbrnXml.Square(0, 100, 100, 20);
        LaserJob plain = Convert(LbrnXml.Layer(0, type: "Scan"), square);
        LaserJob withKerf = Convert(LbrnXml.Layer(0, type: "Scan", extra: "<kerf Value=\"0.5\"/>"), square);

        Assert.Equal(plain.Bytes, withKerf.Bytes);
        Assert.Contains(withKerf.Warnings, w => w.Contains("kerf only works on Line layers"));
    }
}
