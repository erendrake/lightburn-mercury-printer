using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Conversion;

public class JobBuilderTests
{
    private const int XOffset = 490;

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

        Assert.Throws<InvalidOperationException>(() => Build(idle));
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
}
