using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Conversion;

public class JobBuilderTests
{
    private const int XOffset = JobDecoder.XOffsetAt500Dpi;

    private static List<Point2> Square(double left, double top, double size) =>
        [new(left, top), new(left + size, top), new(left + size, top + size), new(left, top + size), new(left, top)];

    private static PenWork CutPen(string name, double left, double top, double size, double power = 50, double speed = 50, int passes = 1)
    {
        PenWork pen = new() { Name = name, Detail = "Line", Power = power, Speed = speed, Passes = passes };
        pen.Cuts.Add(Square(left, top, size));
        return pen;
    }

    private static PenWork FillPen(string name, double left, double top, double size)
    {
        PenWork pen = new() { Name = name, Detail = "Fill", Power = 50, Speed = 50 };
        pen.Fills.Add(new FillRegion([Square(left, top, size)], EvenOdd: true));
        return pen;
    }

    private static LaserJob Build(LaserSettings settings, params PenWork[] pens) =>
        JobBuilder.Build(settings, "Job", pens, notes: [], allowMove: true);

    private static LaserJob Build(params PenWork[] pens) => Build(new LaserSettings(), pens);

    [Fact]
    public void A_pen_without_air_clears_its_bit()
    {
        PenWork noAir = new() { Name = "b", Detail = "Fill", Power = 50, Speed = 50, AirWhileEngraving = false };
        noAir.Fills.Add(new FillRegion([Square(200, 100, 10)], EvenOdd: true));

        DecodedJob job = JobDecoder.Decode(Build(FillPen("a", 100, 100, 10), noAir).Bytes);

        Assert.Equal(65535 & ~2, job.AirMask);
    }

    [Fact]
    public void All_pens_with_air_give_65535()
    {
        DecodedJob job = JobDecoder.Decode(Build(FillPen("a", 100, 100, 10), FillPen("b", 200, 100, 10)).Bytes);

        Assert.Equal(65535, job.AirMask);
    }

    [Fact]
    public void Coordinates_are_rounded_to_whole_pixels_for_cutting()
    {
        DecodedJob job = JobDecoder.Decode(Build(CutPen("a", left: 100.4, top: 200.6, size: 50)).Bytes);

        Assert.Equal(new PixelPoint(100 + XOffset, 201), job.CutPoints(1)[0]);
        Assert.Equal(new PixelPoint(150 + XOffset, 251), job.CutPoints(1)[2]);
    }

    [Fact]
    public void All_fills_of_one_pen_are_engraved_as_one_picture()
    {
        PenWork pen = FillPen("a", 100, 100, 10);
        pen.Fills.Add(new FillRegion([Square(200, 100, 10)], EvenOdd: true));
        DecodedJob job = JobDecoder.Decode(Build(pen).Bytes);

        Assert.Equal(200, job.BurnedPixels(1).Count);
        Assert.Equal(10, job.Rows.Count);                   // both squares in the same ten rows
    }

    [Fact]
    public void A_pen_with_both_fills_and_cuts_does_the_fills_first()
    {
        PenWork pen = FillPen("a", 100, 100, 10);
        pen.Cuts.Add(Square(300, 100, 10));
        LaserJob job = Build(pen);

        Assert.Contains("engrave 0.6 x 0.6 mm, cut 1 path(s)", job.Report);
        Assert.Contains("ESC%E;PR;PU", JobDecoder.Decode(job.Bytes).CommandText);
    }

    [Fact]
    public void A_pen_with_no_work_keeps_its_number_and_is_marked_not_used()
    {
        PenWork idle = new() { Name = "idle", Detail = "Line", Power = 10, Speed = 10 };
        LaserJob job = Build(idle, CutPen("busy", 100, 100, 10));

        Assert.Contains("  1  idle        Line        10       -       10       1  not used", job.Report);
        Assert.Equal(2, JobDecoder.Decode(job.Bytes).Cuts[0].Pen);
    }

    [Fact]
    public void The_report_gives_the_size_and_position_in_millimetres()
    {
        // 500 px is one inch.
        LaserJob job = Build(CutPen("a", left: 500, top: 1000, size: 500));

        Assert.Contains("Drawing: 25.4 x 25.4 mm, top-left corner at 25.4, 50.8 mm from the laser's home corner. 500 DPI.", job.Report);
    }

    [Fact]
    public void Notes_are_listed_at_the_end_of_the_report()
    {
        LaserJob job = JobBuilder.Build(new LaserSettings(), "Job", [CutPen("a", 100, 100, 10)],
                                        notes: ["first thing", "second thing"], allowMove: false);

        Assert.EndsWith($"Note: first thing{Environment.NewLine}Note: second thing{Environment.NewLine}", job.Report);
    }

    [Fact]
    public void The_head_parks_10_mm_right_of_the_drawing_at_the_top()
    {
        DecodedJob job = JobDecoder.Decode(Build(CutPen("a", left: 500, top: 1000, size: 500)).Bytes);

        // Right edge at 50.8 mm, so park at 60.8 mm = 1197 px.
        Assert.Equal(new PixelPoint(1197 + XOffset, 1), job.End);
    }

    [Fact]
    public void Parking_never_goes_past_the_right_edge_of_the_table()
    {
        int tableWidthPx = (int)Math.Round(MercuryMachine.TableXmm * 500 / 25.4);
        DecodedJob job = JobDecoder.Decode(Build(CutPen("a", left: tableWidthPx - 150, top: 100, size: 100)).Bytes);

        Assert.Equal(tableWidthPx + XOffset, job.End.X);
    }

    [Fact]
    public void Parking_can_be_turned_off()
    {
        LaserSettings settings = new() { ParkTopRight = false };
        DecodedJob job = JobDecoder.Decode(Build(settings, CutPen("a", 500, 1000, 500)).Bytes);

        Assert.Equal(job.Cuts[^1].To, job.End);
    }

    [Fact]
    public void The_resolution_setting_is_used_for_the_job()
    {
        LaserSettings settings = new() { Dpi = 250 };
        LaserJob job = Build(settings, CutPen("a", 250, 250, 250));

        Assert.Contains("SC0,250,0,250", JobDecoder.Decode(job.Bytes).CommandText);
        Assert.Contains("Drawing: 25.4 x 25.4 mm", job.Report);
    }

    [Fact]
    public void Move_settings_are_ignored_when_moving_is_not_allowed()
    {
        LaserSettings settings = new() { MoveTopLeftToXmm = 30, MoveTopLeftToYmm = 20 };
        LaserJob job = JobBuilder.Build(settings, "Job", [CutPen("a", 500, 1000, 500)], notes: [], allowMove: false);

        Assert.Contains("top-left corner at 25.4, 50.8 mm", job.Report);
    }

    [Fact]
    public void A_drawing_wider_than_the_table_is_refused_with_its_extent()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => Build(CutPen("a", left: 12000, top: 100, size: 1000)));

        Assert.Contains("609.6 to 660.4 mm across", error.Message);
        Assert.Contains("off the 597 x 410 mm bed", error.Message);
    }

    [Fact]
    public void A_drawing_left_of_or_above_the_table_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => Build(CutPen("a", left: -50, top: 100, size: 100)));
        Assert.Throws<InvalidOperationException>(() => Build(CutPen("a", left: 100, top: -50, size: 100)));
    }

    [Fact]
    public void A_drawing_that_exactly_fills_the_table_is_accepted()
    {
        double widthPx = MercuryMachine.TableXmm * 500 / 25.4, heightPx = MercuryMachine.TableYmm * 500 / 25.4;
        PenWork pen = new() { Name = "edge", Power = 50, Speed = 50 };
        pen.Cuts.Add([new(0, 0), new(widthPx, 0), new(widthPx, heightPx), new(0, heightPx), new(0, 0)]);

        Assert.Equal(4, JobDecoder.Decode(Build(pen).Bytes).Cuts.Count);
    }

    [Theory]
    [InlineData(101, 50)]
    [InlineData(-1, 50)]
    [InlineData(50, 0.05)]
    [InlineData(50, 100.5)]
    public void Power_or_speed_out_of_range_is_refused_by_name(double power, double speed)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => Build(CutPen("wild", 100, 100, 10, power, speed)));

        Assert.Contains("\"wild\"", error.Message);
    }

    [Fact]
    public void No_pens_with_work_is_refused()
    {
        PenWork idle = new() { Name = "idle", Power = 10, Speed = 10 };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Build(idle));

        Assert.StartsWith("Nothing to do", error.Message);
    }

    private static LaserSettings SmallBed() => new() { WorkspaceWidthMm = 20 * 25.4, WorkspaceHeightMm = 12 * 25.4 };

    [Fact]
    public void Work_past_the_front_of_a_smaller_bed_is_refused()
    {
        // 7000 px at 500 DPI is 355.6 mm down: on the machine, but past a 12 inch bed.
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => Build(SmallBed(), CutPen("a", left: 100, top: 7000, size: 100)));

        Assert.Contains("off the 508 x 304.8 mm bed", error.Message);
        Assert.Contains("check the bed size in Settings", error.Message);
    }

    [Fact]
    public void The_picture_is_the_bed_in_use()
    {
        JobPicture picture = Build(SmallBed(), CutPen("a", left: 100, top: 100, size: 100)).Picture!;

        Assert.Equal(508, picture.TableWidthMm, 6);
        Assert.Equal(304.8, picture.TableHeightMm, 6);
    }

    [Fact]
    public void A_bed_bigger_than_the_machine_is_held_to_what_the_head_reaches()
    {
        LaserSettings tooBig = new() { WorkspaceWidthMm = 900, WorkspaceHeightMm = 900 };

        JobPicture picture = Build(tooBig, CutPen("a", left: 100, top: 100, size: 100)).Picture!;
        Assert.Equal(597, picture.TableWidthMm);
        Assert.Equal(410, picture.TableHeightMm);
        Assert.Throws<InvalidOperationException>(() => Build(tooBig, CutPen("a", left: 100, top: 9500, size: 100)));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 4)]
    public void KeepEveryPoint_keeps_collinear_points_and_a_normal_pen_merges_them(bool keep, int segments)
    {
        PenWork pen = new() { Name = "Line", Detail = "Line", Power = 50, Speed = 50, KeepEveryPoint = keep };
        pen.Cuts.Add([new(100, 100), new(200, 100), new(300, 100), new(400, 100), new(500, 100)]);
        DecodedJob job = JobDecoder.Decode(Build(pen).Bytes);
        Assert.Equal(segments, job.CutsFor(1).Count());
    }

    // ---- engrave order ----

    private static LaserSettings FrontToBack() => new() { EngraveOrder = EngraveOrder.FrontToBack };

    private static void AssertRowsNeverMoveForward(DecodedJob job) => JobAssert.SmokeNeverCrossesFinishedWork(job);

    [Fact]
    public void Back_to_front_engraves_in_pen_order_from_the_back()
    {
        DecodedJob job = JobDecoder.Decode(Build(FillPen("back", 100, 100, 10), FillPen("front", 100, 300, 10)).Bytes);

        Assert.Equal(1, job.Rows[0].Pen);
        Assert.Equal(100, job.Rows[0].Y);
    }

    [Fact]
    public void Front_to_back_does_the_box_at_the_front_first_even_on_a_later_pen()
    {
        PenWork back = FillPen("back", 100, 100, 10);
        PenWork front = FillPen("front", 100, 300, 10);

        DecodedJob job = JobDecoder.Decode(Build(FrontToBack(), back, front).Bytes);

        Assert.Equal(2, job.Rows[0].Pen);
        AssertRowsNeverMoveForward(job);
        DecodedJob usual = JobDecoder.Decode(Build(back, front).Bytes);
        Assert.Equal(usual.BurnedPixels(1), job.BurnedPixels(1));
        Assert.Equal(usual.BurnedPixels(2), job.BurnedPixels(2));
    }

    [Fact]
    public void Front_to_back_works_through_a_grid_of_boxes_on_different_pens_front_row_first()
    {
        // Two rows of three boxes, each box its own pen, like the test pattern.
        PenWork[] pens = [.. Enumerable.Range(0, 6).Select(i => FillPen($"p{i}", 100 + i % 3 * 40, 100 + i / 3 * 40, 20))];

        DecodedJob job = JobDecoder.Decode(Build(FrontToBack(), pens).Bytes);

        Assert.Equal([4, 5, 6, 1, 2, 3], job.PenSelections.Distinct());
        AssertRowsNeverMoveForward(job);
    }

    [Fact]
    public void Front_to_back_does_one_pens_boxes_front_first()
    {
        PenWork pen = FillPen("a", 100, 100, 10);
        pen.Fills.Add(new FillRegion([Square(100, 200, 10)], EvenOdd: true));

        DecodedJob job = JobDecoder.Decode(Build(FrontToBack(), pen).Bytes);

        Assert.Equal(job.EngravedBounds(1).Bottom, job.Rows[0].Y);
        AssertRowsNeverMoveForward(job);
        Assert.Equal(JobDecoder.Decode(Build(pen).Bytes).BurnedPixels(1), job.BurnedPixels(1));
    }

    [Fact]
    public void Front_to_back_repeats_each_box_for_its_passes_before_moving_back()
    {
        PenWork pen = new() { Name = "a", Detail = "Fill", Power = 50, Speed = 50, Passes = 2 };
        pen.Fills.Add(new FillRegion([Square(100, 100, 10)], EvenOdd: true));
        pen.Fills.Add(new FillRegion([Square(100, 200, 10)], EvenOdd: true));

        DecodedJob job = JobDecoder.Decode(Build(FrontToBack(), pen).Bytes);

        // A new run of rows starts wherever the head does not just step back one row.
        List<int> runStarts = [.. job.Rows.Where((r, i) => i == 0 || r.Y != job.Rows[i - 1].Y - 1).Select(r => r.Y)];
        int front = job.EngravedBounds(1).Bottom;
        Assert.Equal([front, front, front - 100, front - 100], runStarts);
    }

    [Fact]
    public void Front_to_back_keeps_the_report_the_same()
    {
        PenWork back = FillPen("back", 100, 100, 10);
        PenWork front = FillPen("front", 100, 300, 10);

        Assert.Equal(Build(back, front).Report, Build(FrontToBack(), back, front).Report);
    }

    [Fact]
    public void Back_to_front_burns_in_front_of_finished_work_which_is_why_front_to_back_exists()
    {
        PenWork pen = FillPen("a", 100, 100, 10);
        pen.Fills.Add(new FillRegion([Square(100, 200, 10)], EvenOdd: true));

        DecodedJob job = JobDecoder.Decode(Build(pen).Bytes);

        Assert.ThrowsAny<Exception>(() => JobAssert.SmokeNeverCrossesFinishedWork(job));
    }

    // ---- cut order ----

    private static LaserJob BuildCuts(CutOrder order, params PenWork[] pens) =>
        JobBuilder.Build(new LaserSettings(), "Job", pens, notes: [], allowMove: false, cutOrder: order);

    /// <summary>The top-left corner of each cut path, in the order they are cut.</summary>
    private static List<PixelPoint> CutStarts(LaserJob job)
    {
        List<CutSegment> cuts = JobDecoder.Decode(job.Bytes).Cuts;
        return [.. cuts.Where((c, i) => i == 0 || cuts[i - 1].To != c.From).Select(c => c.From)];
    }

    private static PixelPoint At(int x, int y) => new(x + XOffset, y);

    [Fact]
    public void A_hole_drawn_after_its_outline_is_still_cut_first()
    {
        PenWork pen = CutPen("cut", 100, 100, 100);
        pen.Cuts.Add(Square(140, 140, 10));

        LaserJob job = BuildCuts(CutOrder.InnerFirstInEachLayer, pen);

        Assert.Equal([At(140, 140), At(100, 100)], CutStarts(job));
        Assert.Empty(job.Warnings);
    }

    [Fact]
    public void Nested_parts_are_cut_from_the_inside_out()
    {
        PenWork pen = CutPen("cut", 100, 100, 200);
        pen.Cuts.Add(Square(120, 120, 100));
        pen.Cuts.Add(Square(150, 150, 10));
        pen.Cuts.Add(Square(400, 100, 10));                 // off to the side: keeps its place among the outermost

        Assert.Equal([At(150, 150), At(120, 120), At(100, 100), At(400, 100)],
                     CutStarts(BuildCuts(CutOrder.InnerFirstInEachLayer, pen)));
    }

    [Fact]
    public void Layer_order_wins_by_default_and_an_outline_cut_too_early_is_flagged()
    {
        PenWork outline = CutPen("Cut", 100, 100, 100);
        PenWork score = CutPen("Score", 140, 140, 10);

        LaserJob job = BuildCuts(CutOrder.InnerFirstInEachLayer, outline, score);

        Assert.Equal([At(100, 100), At(140, 140)], CutStarts(job));
        string warning = Assert.Single(job.Warnings);
        Assert.Contains("Layer Cut cuts around lines of layer Score", warning);
        Assert.Contains("drag Score above Cut", warning);
    }

    [Fact]
    public void Inner_first_across_layers_cuts_the_inner_layer_first_with_its_passes()
    {
        PenWork outline = CutPen("Cut", 100, 100, 100);
        PenWork score = CutPen("Score", 140, 140, 10, passes: 2);

        LaserJob job = BuildCuts(CutOrder.InnerFirst, outline, score);

        // Both passes of the score square (4 sides each), then the outline.
        Assert.Equal([.. Enumerable.Repeat(2, 8), .. Enumerable.Repeat(1, 4)], JobDecoder.Decode(job.Bytes).Cuts.Select(c => c.Pen));
        Assert.Empty(job.Warnings);
    }

    [Fact]
    public void With_inner_shapes_first_off_the_drawing_order_is_kept_and_flagged()
    {
        PenWork pen = CutPen("cut", 100, 100, 100);
        pen.Cuts.Add(Square(140, 140, 10));

        LaserJob job = BuildCuts(CutOrder.AsListed, pen);

        Assert.Equal([At(100, 100), At(140, 140)], CutStarts(job));
        Assert.Contains("turn on Cut inner shapes first", Assert.Single(job.Warnings));
    }

    [Fact]
    public void Cuts_side_by_side_keep_their_order_and_raise_nothing()
    {
        PenWork a = CutPen("a", 300, 100, 10), b = CutPen("b", 100, 100, 10);

        LaserJob job = BuildCuts(CutOrder.InnerFirst, a, b);

        Assert.Equal([At(300, 100), At(100, 100)], CutStarts(job));
        Assert.Empty(job.Warnings);
    }
}
