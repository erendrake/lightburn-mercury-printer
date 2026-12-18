using System.Globalization;
using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Machine;

public class JobWriterTests
{
    private const int XOffset = 490;        // machine X = page X + 490 at 500 DPI
    private const string DeviceSetup = "ESC*t500R;ESC*U200R;ESC*U200V;ESC*M4300F;ESC*b1M;";

    private static readonly PenSetting[] TwoPens = [new(500, 50), new(20, 100)];

    private static JobWriter NewWriter() => new(500, "Job", TwoPens);

    private static string AsText(byte[] job) => Encoding.Latin1.GetString(job);

    // ---- header ----

    [Fact]
    public void Header_sets_all_16_pens_and_gives_unused_ones_zero_power()
    {
        string unused = string.Concat(Enumerable.Repeat("VS500;FS0;", 14));
        string expected = "\x1b%NJob\x1bIN;VS500;FS50;VS20;FS100;" + unused +
                          "RS65535;PIAuto;IP0,0,2032,2032;SC0,500,0,500;PU;PG;";

        Assert.Equal(expected, AsText(NewWriter().Finish(parkAtPageX: null)));
    }

    [Theory]
    [InlineData("Dad's sign", "Dad's sign")]
    [InlineData("café ☃", "caf ")]        // only plain ASCII goes to the laser
    [InlineData("", "job")]
    public void Header_keeps_only_plain_characters_in_the_job_name(string name, string sent)
    {
        byte[] job = new JobWriter(500, name, TwoPens).Finish(null);

        Assert.Equal(sent, JobDecoder.Decode(job).Name);
    }

    [Fact]
    public void Constructor_rejects_a_resolution_the_laser_does_not_offer()
    {
        Assert.Throws<ArgumentException>(() => new JobWriter(400, "Job", TwoPens));
    }

    [Fact]
    public void Constructor_rejects_more_than_16_pens()
    {
        PenSetting[] seventeen = Enumerable.Repeat(new PenSetting(500, 50), 17).ToArray();

        Assert.Throws<ArgumentException>(() => new JobWriter(500, "Job", seventeen));
    }

    // ---- engraving ----

    [Fact]
    public void FillRect_burns_exactly_the_rectangle_asked_for()
    {
        JobWriter writer = NewWriter();
        writer.FillRect(pen: 1, left: 100, top: 50, width: 20, height: 10);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        HashSet<PixelPoint> expected = [];
        for (int y = 50; y < 60; y++)
        {
            for (int x = 100; x < 120; x++) expected.Add(new PixelPoint(x + XOffset, y));
        }
        Assert.True(expected.SetEquals(job.BurnedPixels(1)));
    }

    [Fact]
    public void Engraving_starts_with_the_sequence_from_the_real_job()
    {
        JobWriter writer = NewWriter();
        writer.FillRect(1, 100, 50, 20, 10);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        // The row starts 18 bytes (144 px) of run-up before the content, and the first
        // move goes to one pixel left of that.
        int rowLeft = 100 + XOffset - 144;
        Assert.StartsWith("ESCIN;", job.CommandText);
        Assert.Contains($"PA{rowLeft - 1},50;SP1;PR1,0;{DeviceSetup}ESC%A;", job.CommandText);
        Assert.Equal(rowLeft, job.Rows[0].Left);
    }

    [Fact]
    public void Engraved_rows_are_padded_for_run_up_and_are_a_multiple_of_8_bytes()
    {
        JobWriter writer = NewWriter();
        writer.FillRect(1, 100, 50, 20, 1);
        DecodedRow row = Assert.Single(JobDecoder.Decode(writer.Finish(null)).Rows);

        // 18 pad + 3 content + 18 pad = 39 bytes, rounded up to 40.
        Assert.Equal(40, row.Pixels.Length);
        Assert.Equal(144, row.BurnedXs().First() - row.Left);
    }

    [Fact]
    public void Run_up_padding_depends_on_the_pens_speed()
    {
        JobWriter writer = NewWriter();
        writer.FillRect(pen: 2, 100, 50, 20, 1);            // pen 2 is slow: speed 2.0
        DecodedRow row = Assert.Single(JobDecoder.Decode(writer.Finish(null)).Rows);

        Assert.Equal(MercuryMachine.RasterPadBytes(20, 500) * 8, row.BurnedXs().First() - row.Left);
    }

    [Fact]
    public void Engraved_rows_go_back_and_forth()
    {
        JobWriter writer = NewWriter();
        writer.FillRect(1, 100, 50, 20, 4);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(new List<bool> { true, false, true, false }, job.Rows.Select(r => r.LeftToRight).ToList());
        Assert.Equal(new List<int> { 50, 51, 52, 53 }, job.Rows.Select(r => r.Y).ToList());
    }

    [Fact]
    public void Blank_rows_are_skipped()
    {
        MonoBitmap bitmap = new(16, 6);
        bitmap.SetRun(0, 0, 15);
        bitmap.SetRun(5, 0, 15);

        JobWriter writer = NewWriter();
        writer.EngraveBitmap(1, 100, 50, bitmap);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(new List<int> { 50, 55 }, job.Rows.Select(r => r.Y).ToList());
    }

    [Fact]
    public void Each_row_is_trimmed_to_its_own_content()
    {
        MonoBitmap bitmap = new(400, 2);
        bitmap.Set(8, 0);            // top row: one pixel near the left
        bitmap.Set(395, 1);          // bottom row: one pixel near the right

        JobWriter writer = NewWriter();
        writer.EngraveBitmap(1, 100, 50, bitmap);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(
            new HashSet<PixelPoint> { new(100 + 8 + XOffset, 50), new(100 + 395 + XOffset, 51) },
            job.BurnedPixels(1));
        Assert.NotEqual(job.Rows[0].Left, job.Rows[1].Left);
        Assert.All(job.Rows, row => Assert.Equal(40, row.Pixels.Length));
    }

    [Fact]
    public void A_second_engraving_pen_is_selected_between_rows()
    {
        JobWriter writer = NewWriter();
        writer.FillRect(1, 100, 50, 20, 2);
        writer.FillRect(2, 300, 50, 20, 2);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(new List<int> { 1, 2 }, job.PenSelections);
        Assert.Equal(2, job.RowsFor(1).Count());
        Assert.Equal(2, job.RowsFor(2).Count());
        Assert.Equal((300 + XOffset, 50, 319 + XOffset, 51), job.EngravedBounds(2));
    }

    [Fact]
    public void Engraving_the_same_area_twice_sends_it_twice()
    {
        JobWriter writer = NewWriter();
        writer.FillRect(1, 100, 50, 20, 3);
        writer.FillRect(1, 100, 50, 20, 3);

        Assert.Equal(6, JobDecoder.Decode(writer.Finish(null)).Rows.Count);
    }

    [Fact]
    public void Engraving_after_cutting_is_refused()
    {
        JobWriter writer = NewWriter();
        writer.CutPath(1, [(0, 0), (10, 0)]);

        Assert.Throws<InvalidOperationException>(() => writer.FillRect(1, 100, 50, 20, 10));
    }

    [Fact]
    public void Engraving_with_a_pen_that_has_no_settings_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewWriter().FillRect(pen: 3, 100, 50, 20, 10));
    }

    [Fact]
    public void An_engraving_only_job_leaves_raster_mode_before_it_ends()
    {
        JobWriter writer = NewWriter();
        writer.FillRect(1, 100, 50, 20, 1);

        Assert.EndsWith("ESC%E;PU;PG;", JobDecoder.Decode(writer.Finish(null)).CommandText);
    }

    // ---- cutting ----

    [Fact]
    public void A_cut_only_job_starts_with_the_sequence_from_the_driver_code()
    {
        JobWriter writer = NewWriter();
        writer.CutPath(2, [(100, 50), (200, 50), (200, 150)]);
        string commands = JobDecoder.Decode(writer.Finish(null)).CommandText;

        Assert.EndsWith($"{DeviceSetup}PU;PA{100 + XOffset},50;SP2;ESC%E;SP2;PR;PD100,0;PD0,100;PU;PG;", commands);
    }

    [Fact]
    public void Cuts_after_engraving_leave_raster_mode_and_travel_with_the_laser_off()
    {
        JobWriter writer = NewWriter();
        writer.FillRect(1, 100, 50, 16, 1);                 // one row, so the head ends at its right edge
        writer.CutPath(1, [(100, 80), (150, 80)]);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        int headAfterRow = job.Rows[0].Right;
        int travel = 100 + XOffset - headAfterRow;
        Assert.EndsWith($"ESC%E;PR;PU{travel},30;PD50,0;PU;PG;", job.CommandText);
        Assert.Equal(new List<int> { 1 }, job.PenSelections);        // same pen: no second SP
    }

    [Fact]
    public void CutPath_cuts_along_every_segment_in_machine_coordinates()
    {
        JobWriter writer = NewWriter();
        writer.CutPath(1, [(100, 50), (200, 50), (200, 150), (100, 150), (100, 50)]);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(
            new List<PixelPoint> { new(590, 50), new(690, 50), new(690, 150), new(590, 150), new(590, 50) },
            job.CutPoints(1));
    }

    [Fact]
    public void A_path_that_starts_elsewhere_is_reached_without_cutting()
    {
        JobWriter writer = NewWriter();
        writer.CutPath(1, [(100, 50), (200, 50)]);
        writer.CutPath(1, [(300, 80), (400, 80)]);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(2, job.Cuts.Count);
        Assert.Contains("PD100,0;PR;PU100,30;PD100,0;", job.CommandText);
    }

    [Fact]
    public void A_path_that_continues_from_the_head_needs_no_travel_move()
    {
        JobWriter writer = NewWriter();
        writer.CutPath(1, [(100, 50), (200, 50)]);
        writer.CutPath(1, [(200, 50), (200, 90)]);

        Assert.Contains("PD100,0;PD0,40;", JobDecoder.Decode(writer.Finish(null)).CommandText);
    }

    [Fact]
    public void Changing_pen_between_cuts_selects_the_new_pen()
    {
        JobWriter writer = NewWriter();
        writer.CutPath(1, [(100, 50), (200, 50)]);
        writer.CutPath(2, [(200, 50), (200, 90)]);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Contains("PD100,0;SP2;PD0,40;", job.CommandText);
        Assert.Single(job.CutsFor(1));
        Assert.Single(job.CutsFor(2));
    }

    [Fact]
    public void Repeated_points_do_not_produce_empty_cuts()
    {
        JobWriter writer = NewWriter();
        writer.CutPath(1, [(100, 50), (100, 50), (200, 50), (200, 50)]);

        Assert.Single(JobDecoder.Decode(writer.Finish(null)).Cuts);
    }

    // ---- ending ----

    [Fact]
    public void Finish_parks_the_head_at_the_top_at_the_page_position_asked_for()
    {
        JobWriter writer = NewWriter();
        writer.CutPath(1, [(100, 50), (200, 50)]);
        DecodedJob job = JobDecoder.Decode(writer.Finish(parkAtPageX: 1000));

        Assert.Equal(new PixelPoint(1000 + XOffset, 1), job.End);
        Assert.EndsWith("PU;PR800,-49;PG;", job.CommandText);
    }

    [Fact]
    public void Finish_can_only_be_called_once()
    {
        JobWriter writer = NewWriter();
        writer.Finish(null);

        Assert.Throws<InvalidOperationException>(() => writer.Finish(null));
    }

    // ---- engrave order ----

    [Fact]
    public void Front_to_back_sends_the_rows_from_the_bottom_up_with_the_same_pixels()
    {
        JobWriter backToFront = NewWriter();
        backToFront.FillRect(1, 100, 50, 20, 4);
        JobWriter frontToBack = new(500, "Job", TwoPens, JobOptions.For(EngraveOrder.FrontToBack));
        frontToBack.FillRect(1, 100, 50, 20, 4);

        DecodedJob usual = JobDecoder.Decode(backToFront.Finish(null));
        DecodedJob reversed = JobDecoder.Decode(frontToBack.Finish(null));

        Assert.Equal([50, 51, 52, 53], usual.Rows.Select(r => r.Y));
        Assert.Equal([53, 52, 51, 50], reversed.Rows.Select(r => r.Y));
        Assert.Equal(usual.BurnedPixels(1), reversed.BurnedPixels(1));
        Assert.Contains("PR0,-1", reversed.Commands);         // each row steps back toward home
    }

    [Fact]
    public void Front_to_back_rows_still_go_back_and_forth()
    {
        JobWriter writer = new(500, "Job", TwoPens, JobOptions.For(EngraveOrder.FrontToBack));
        writer.FillRect(1, 100, 50, 20, 4);

        Assert.Equal([true, false, true, false], JobDecoder.Decode(writer.Finish(null)).Rows.Select(r => r.LeftToRight));
    }

    [Fact]
    public void Front_to_back_skips_a_blank_band_with_one_move_back()
    {
        MonoBitmap bitmap = new(16, 6);
        bitmap.SetRun(0, 0, 15);
        bitmap.SetRun(5, 0, 15);
        JobWriter writer = new(500, "Job", TwoPens, JobOptions.For(EngraveOrder.FrontToBack));
        writer.EngraveBitmap(1, 100, 50, bitmap);

        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal([55, 50], job.Rows.Select(r => r.Y));
    }

    // ---- the PC's language ----

    [Fact]
    public void The_job_is_the_same_whatever_the_PCs_language_uses_for_a_minus_sign()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        byte[] usual = JobWithMovesBackwards();
        CultureInfo swedish = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        swedish.NumberFormat.NegativeSign = "\u2212";      // what Swedish and Norwegian use
        try
        {
            CultureInfo.CurrentCulture = swedish;

            Assert.Equal(usual, JobWithMovesBackwards());
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>Fills, cuts, a probe and a relative start, each with moves to the left and toward the back.</summary>
    private static byte[] JobWithMovesBackwards()
    {
        JobWriter job = NewWriter();
        job.FillRect(1, 2000, 2000, 64, 3);
        job.CutPath(2, [(1000, 1000), (500, 500), (1000, 1000)]);
        job.Probe(ShapeProbe.BezierRelative, 2, (300, 300), 50);
        JobWriter fromHead = new(500, "Job", TwoPens, JobOptions.Default with { RelativeStart = true });
        fromHead.CutPath(2, [(-100, -100), (-200, -200)]);
        return [.. job.Finish(parkAtPageX: 0), .. fromHead.Finish(null)];
    }
}
