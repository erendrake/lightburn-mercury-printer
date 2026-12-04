using MercuryLaser.Calibration;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Calibration;

public class TestPatternTests
{
    private const int XOffset = 490;

    private static int Px(double mm) => (int)Math.Round(mm * 500 / 25.4);

    private static readonly LaserJob Pattern = TestPattern.Build(new LaserSettings());
    private static readonly DecodedJob Job = JobDecoder.Decode(Pattern.Bytes);

    [Fact]
    public void The_default_pattern_is_155_by_55_mm()
    {
        Assert.Equal((155.0, 55.0), TestPattern.Size(new LaserSettings()));
    }

    [Fact]
    public void There_are_13_pens_six_fills_six_outlines_and_the_cutout()
    {
        List<PenSetting> used = Job.Pens.Take(13).ToList();

        // Fills: powers 20, 40, 60 across; speeds 50 then 100 down.
        Assert.Equal(new PenSetting(500, 20), used[0]);
        Assert.Equal(new PenSetting(500, 60), used[2]);
        Assert.Equal(new PenSetting(1000, 20), used[3]);
        // Outlines: powers 10, 20, 40 across; speeds 5 then 15 down.
        Assert.Equal(new PenSetting(50, 10), used[6]);
        Assert.Equal(new PenSetting(150, 40), used[11]);
        // Cutout: full power, slow.
        Assert.Equal(new PenSetting(20, 100), used[12]);
        Assert.All(Job.Pens.Skip(13), pen => Assert.Equal(PenSetting.Unused, pen));
    }

    [Fact]
    public void Pens_run_in_order_engraving_first()
    {
        Assert.Equal(Enumerable.Range(1, 13).ToList(), Job.PenSelections);
        Assert.Empty(Job.RowsFor(7));
        Assert.Empty(Job.CutsFor(6));
    }

    [Fact]
    public void The_first_fill_square_is_20_mm_at_the_margin_inside_the_origin()
    {
        // Origin 30, 20 mm; margin 5 mm; cell 20 mm.
        int left = Px(35) + XOffset, top = Px(25), size = Px(20);

        Assert.Equal((left, top, left + size - 1, top + size - 1), Job.EngravedBounds(1));
        Assert.Equal(size * size, Job.BurnedPixels(1).Count);
    }

    [Fact]
    public void Fill_squares_step_across_by_cell_plus_gap_and_down_by_the_same()
    {
        (int left1, int top1, _, _) = Job.EngravedBounds(1);
        (int left2, int top2, _, _) = Job.EngravedBounds(2);
        (int left4, int top4, _, _) = Job.EngravedBounds(4);

        Assert.Equal(Px(35 + 25) - Px(35), left2 - left1);
        Assert.Equal(top1, top2);
        Assert.Equal(left1, left4);
        Assert.Equal(Px(25 + 25) - Px(25), top4 - top1);
    }

    [Fact]
    public void Each_outline_is_a_closed_square()
    {
        for (int pen = 7; pen <= 12; pen++)
        {
            List<PixelPoint> corners = Job.CutPoints(pen);

            Assert.Equal(5, corners.Count);
            Assert.Equal(corners[0], corners[^1]);
            Assert.Equal(Px(20), corners[1].X - corners[0].X);
            Assert.Equal(Px(20), corners[2].Y - corners[1].Y);
        }
    }

    [Fact]
    public void The_first_outline_sits_in_the_fourth_column()
    {
        // Three fill columns come first: 5 + 3 * 25 = 80 mm in from the pattern's left edge.
        Assert.Equal(new PixelPoint(Px(30 + 80) + XOffset, Px(25)), Job.CutPoints(7)[0]);
    }

    [Fact]
    public void The_cutout_goes_around_everything_and_is_cut_last()
    {
        List<PixelPoint> corners = Job.CutPoints(13);

        Assert.Equal(new PixelPoint(Px(30) + XOffset, Px(20)), corners[0]);
        Assert.Equal(new PixelPoint(Px(30) + Px(155) + XOffset, Px(20) + Px(55)), corners[2]);
        Assert.Equal(13, Job.Cuts[^1].Pen);
    }

    [Fact]
    public void The_head_parks_10_mm_right_of_the_pattern_at_the_top()
    {
        Assert.Equal(new PixelPoint(Px(30 + 155 + 10) + XOffset, 1), Job.End);
    }

    [Fact]
    public void The_legend_lists_every_pen_and_the_position()
    {
        Assert.Contains("  1  fill        20     50  column 1, row 1", Pattern.Report);
        Assert.Contains(" 12  outline     40     15  column 6, row 2", Pattern.Report);
        Assert.Contains(" 13  cutout     100      2  outer rectangle, cut last", Pattern.Report);
        Assert.Contains("Pattern: 155 x 55 mm, top-left corner at 30, 20 mm from home. 500 DPI.", Pattern.Report);
    }

    [Fact]
    public void Turning_the_cutout_off_leaves_12_pens_and_no_outer_cut()
    {
        LaserSettings settings = new() { Cutout = new CutoutSpec { Enabled = false } };
        LaserJob job = TestPattern.Build(settings);

        Assert.DoesNotContain("cutout", job.Report);
        Assert.Equal(Enumerable.Range(1, 12).ToList(), JobDecoder.Decode(job.Bytes).PenSelections);
    }

    [Fact]
    public void Without_parking_the_job_ends_where_the_last_cut_ended()
    {
        LaserSettings settings = new() { ParkTopRight = false };
        DecodedJob job = JobDecoder.Decode(TestPattern.Build(settings).Bytes);

        Assert.Equal(job.Cuts[^1].To, job.End);
    }

    [Fact]
    public void A_pattern_that_does_not_fit_on_the_table_is_refused()
    {
        LaserSettings settings = new() { OriginXmm = 500 };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => TestPattern.Build(settings));
        Assert.Contains("does not fit", error.Message);
    }

    [Fact]
    public void Parking_room_counts_towards_fitting_on_the_table()
    {
        // 475 + 155 = 630 mm fits the 635 mm table, but not with 10 mm of parking room.
        Assert.Throws<InvalidOperationException>(() => TestPattern.Build(new LaserSettings { OriginXmm = 475 }));
        TestPattern.Build(new LaserSettings { OriginXmm = 475, ParkTopRight = false });
    }

    [Fact]
    public void Each_grid_needs_exactly_three_powers_and_two_speeds()
    {
        LaserSettings settings = new() { Fill = new GridSpec { Powers = [10, 20], Speeds = [50, 100] } };

        Assert.Throws<InvalidOperationException>(() => TestPattern.Build(settings));
    }

    [Theory]
    [InlineData(101, 50)]
    [InlineData(-1, 50)]
    [InlineData(50, 0)]
    [InlineData(50, 101)]
    public void Out_of_range_power_or_speed_is_refused(double power, double speed)
    {
        LaserSettings settings = new() { Cutout = new CutoutSpec { Power = power, Speed = speed } };

        Assert.Throws<InvalidOperationException>(() => TestPattern.Build(settings));
    }
}
