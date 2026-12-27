using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;
using MercuryLaser.Xps;

namespace MercuryLaser.Tests.Xps;

public class XpsConverterTests
{
    private const int XOffset = JobDecoder.XOffsetAt500Dpi;

    private static readonly Rgb Black = new(0, 0, 0);
    private static readonly Rgb Red = new(255, 0, 0);
    private static readonly Rgb Blue = new(0, 0, 255);
    private static readonly Rgb White = new(255, 255, 255);

    // The default pens: 1 engrave (black), 2 text (green), 3 score (blue), 4 cut (red).
    private const int EngravePen = 1, ScorePen = 3, CutPen = 4;

    /// <summary>A square in page units (1/96 inch). One inch is 96 units, or 500 pixels.</summary>
    private static XpsShape Square(double left, double top, double size, Rgb? fill = null, Rgb? stroke = null)
    {
        Subpath outline = new() { Closed = true };
        outline.Points.AddRange([new(left, top), new(left + size, top), new(left + size, top + size), new(left, top + size)]);
        return new XpsShape { Subpaths = [outline], EvenOdd = true, Fill = fill, Stroke = stroke };
    }

    private static XpsPage Page(params XpsShape[] shapes)
    {
        XpsPage page = new() { Width = 816, Height = 1056 };
        page.Shapes.AddRange(shapes);
        return page;
    }

    private static LaserJob Convert(params XpsShape[] shapes) => XpsConverter.Convert(new LaserSettings(), Page(shapes));

    [Fact]
    public void A_red_outline_is_cut_with_the_cut_pen()
    {
        DecodedJob job = JobDecoder.Decode(Convert(Square(96, 96, 96, stroke: Red)).Bytes);

        Assert.Empty(job.Rows);
        Assert.Equal(
            new List<PixelPoint> { new(990, 500), new(1490, 500), new(1490, 1000), new(990, 1000), new(990, 500) },
            job.CutPoints(CutPen));
    }

    [Fact]
    public void A_black_fill_is_engraved_with_the_engrave_pen()
    {
        DecodedJob job = JobDecoder.Decode(Convert(Square(96, 96, 96, fill: Black)).Bytes);

        Assert.Empty(job.Cuts);
        Assert.Equal((500 + XOffset, 500, 999 + XOffset, 999), job.EngravedBounds(EngravePen));
    }

    [Fact]
    public void A_shape_with_fill_and_stroke_does_both()
    {
        DecodedJob job = JobDecoder.Decode(Convert(Square(96, 96, 96, fill: Black, stroke: Red)).Bytes);

        Assert.NotEmpty(job.RowsFor(EngravePen));
        Assert.Equal(4, job.CutsFor(CutPen).Count());
    }

    [Fact]
    public void A_color_picks_the_nearest_pen()
    {
        Rgb darkGray = new(40, 40, 40), navy = new(10, 10, 200);
        DecodedJob job = JobDecoder.Decode(
            Convert(Square(96, 96, 96, fill: darkGray), Square(300, 96, 96, stroke: navy)).Bytes);

        Assert.NotEmpty(job.RowsFor(EngravePen));
        Assert.Equal(4, job.CutsFor(ScorePen).Count());
    }

    [Fact]
    public void White_is_ignored()
    {
        LaserJob job = Convert(Square(0, 0, 800, fill: White), Square(96, 96, 96, stroke: Red));

        Assert.Empty(JobDecoder.Decode(job.Bytes).Rows);
        Assert.DoesNotContain("Skipped", job.Report);
    }

    [Fact]
    public void A_fill_in_a_cut_only_color_is_skipped_with_a_note()
    {
        LaserJob job = Convert(Square(96, 96, 96, fill: Red), Square(96, 96, 96, stroke: Red));

        Assert.Empty(JobDecoder.Decode(job.Bytes).Rows);
        Assert.Contains("Note: Skipped 1 filled shape(s) in #FF0000: pen \"cut\" has engrave turned off.", job.Report);
    }

    [Fact]
    public void An_outline_in_an_engrave_only_color_is_skipped_with_a_note()
    {
        LaserJob job = Convert(Square(96, 96, 96, stroke: Black), Square(96, 96, 96, fill: Black));

        Assert.Empty(JobDecoder.Decode(job.Bytes).Cuts);
        Assert.Contains("Note: Skipped 1 outline(s) in #000000: pen \"engrave\" has cut turned off.", job.Report);
    }

    [Fact]
    public void An_open_outline_is_not_closed_for_cutting()
    {
        Subpath line = new();
        line.Points.AddRange([new(96, 96), new(192, 96), new(192, 192)]);
        XpsShape shape = new() { Subpaths = [line], Stroke = Red };

        Assert.Equal(2, JobDecoder.Decode(Convert(shape).Bytes).Cuts.Count);
    }

    [Fact]
    public void Pen_settings_come_from_the_pens_list()
    {
        DecodedJob job = JobDecoder.Decode(Convert(Square(96, 96, 96, stroke: Red)).Bytes);

        Assert.Equal(new PenSetting(1000, 40), job.Pens[0]);       // engrave: power 40, speed 100
        Assert.Equal(new PenSetting(1000, 30), job.Pens[1]);       // text: power 30, speed 100
        Assert.Equal(new PenSetting(150, 20), job.Pens[2]);        // score: power 20, speed 15
        Assert.Equal(new PenSetting(20, 100), job.Pens[3]);        // cut: power 100, speed 2
    }

    [Fact]
    public void Engraving_comes_before_cutting_and_pens_follow_the_list_order()
    {
        DecodedJob job = JobDecoder.Decode(Convert(
            Square(96, 96, 96, stroke: Red), Square(300, 96, 96, stroke: Blue), Square(96, 300, 96, fill: Black)).Bytes);

        Assert.Equal(new List<int> { EngravePen, ScorePen, CutPen }, job.PenSelections);      // the cut-out last
    }

    [Fact]
    public void The_report_shows_each_pens_color_and_marks_unused_pens()
    {
        string report = Convert(Square(96, 96, 96, stroke: Red)).Report;

        Assert.Contains("  4  cut         #FF0000    100       -        2       1  cut 1 path(s)", report);
        Assert.Contains("  1  engrave     #000000     40       -      100       1  not used", report);
    }

    [Fact]
    public void By_default_the_pages_top_left_is_the_tables_home_corner()
    {
        string report = Convert(Square(96, 192, 96, stroke: Red)).Report;

        Assert.Contains("Drawing: 25.4 x 25.4 mm, top-left corner at 25.4, 50.8 mm from the laser's home corner.", report);
    }

    [Fact]
    public void The_move_setting_puts_the_drawings_top_left_corner_at_a_fixed_spot()
    {
        LaserSettings settings = new() { MoveTopLeftToXmm = 30, MoveTopLeftToYmm = 20 };
        LaserJob job = XpsConverter.Convert(settings, Page(Square(400, 700, 96, stroke: Red)));
        List<PixelPoint> corners = JobDecoder.Decode(job.Bytes).CutPoints(CutPen);

        Assert.Contains("top-left corner at 30, 20 mm", job.Report);
        Assert.Equal(new PixelPoint(591 + XOffset, 394), corners[0]);      // 30 mm = 590.55 px, 20 mm = 393.7 px
    }

    [Fact]
    public void Warnings_from_the_reader_reach_the_report()
    {
        XpsPage page = Page(Square(96, 96, 96, stroke: Red));
        page.Warnings.Add("2 piece(s) of text were skipped. Convert text to curves before printing.");

        Assert.Contains("Note: 2 piece(s) of text were skipped.", XpsConverter.Convert(new LaserSettings(), page).Report);
    }

    [Fact]
    public void An_empty_pens_list_is_refused()
    {
        LaserSettings settings = new() { Pens = [] };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => XpsConverter.Convert(settings, Page(Square(96, 96, 96, stroke: Red))));

        Assert.Equal("The pens list is empty.", error.Message);
    }

    [Fact]
    public void A_transparent_pen_color_is_refused()
    {
        LaserSettings settings = new() { Pens = [new PenSpec { Name = "ghost", Color = "#00000000", Cut = true }] };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => XpsConverter.Convert(settings, Page(Square(96, 96, 96, stroke: Red))));
        Assert.Contains("ghost", error.Message);
    }

    [Fact]
    public void A_page_with_nothing_usable_is_refused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Convert(Square(0, 0, 96, fill: White)));

        Assert.Contains("Nothing to do", error.Message);
    }
}
