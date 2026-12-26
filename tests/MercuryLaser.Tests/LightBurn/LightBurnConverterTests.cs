using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

public class LightBurnConverterTests
{
    private const int XOffset = JobDecoder.XOffsetAt500Dpi;
    private const double PxPerMm = 500 / 25.4;
    private const double TableW = MercuryMachine.TableXmm;
    private const double TableH = MercuryMachine.TableYmm;

    /// <summary>The line interval that makes a Fill layer run at 500 DPI, the scale these tests measure in (D50).</summary>
    private const double FiveHundredDpi = 0.0508;

    private static LaserJob Convert(LaserSettings settings, params string[] elements) =>
        LightBurnConverter.Convert(settings, LbrnReader.Parse(LbrnXml.Project(elements)), "Test");

    /// <summary>
    /// LbrnXml.Project carries no mirror flags, which is how LightBurn saves a file from a
    /// device with its origin at front left: y is measured up from the front edge.
    /// </summary>
    private static LaserJob Convert(params string[] elements) => Convert(new LaserSettings(), elements);

    /// <summary>The same drawing saved from a device with its origin at back left (MirrorY set).</summary>
    private static LaserJob ConvertSavedForBackLeft(params string[] elements) =>
        LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(LbrnXml.Project(mirrorY: true, elements)), "Test");

    private static DecodedJob Decoded(params string[] elements) => JobDecoder.Decode(Convert(elements).Bytes);

    private static int Px(double mm) => (int)Math.Round(mm * PxPerMm);

    /// <summary>The pens in the order they were first selected. (A cut-only job selects its first pen twice.)</summary>
    private static List<int> PensUsed(DecodedJob job) => job.PenSelections.Distinct().ToList();

    // ---- from LightBurn's corner to the laser's table ----

    [Theory]
    [InlineData(LightBurnOrigin.BottomLeft, 10, TableH - 20)]
    [InlineData(LightBurnOrigin.TopLeft, 10, 20)]
    [InlineData(LightBurnOrigin.BottomRight, TableW - 10, TableH - 20)]
    [InlineData(LightBurnOrigin.TopRight, TableW - 10, 20)]
    public void ToPagePixels_measures_from_the_chosen_corner(LightBurnOrigin origin, double pageXmm, double pageYmm)
    {
        Point2 pixels = LightBurnConverter.ToPagePixels(new Point2(10, 20), new LaserSettings(), origin);

        Assert.Equal(pageXmm * PxPerMm, pixels.X, 6);
        Assert.Equal(pageYmm * PxPerMm, pixels.Y, 6);
    }

    [Fact]
    public void ToPagePixels_uses_the_workspace_size_from_the_settings()
    {
        LaserSettings smallTable = new() { WorkspaceWidthMm = 300, WorkspaceHeightMm = 200 };

        Point2 pixels = LightBurnConverter.ToPagePixels(new Point2(0, 0), smallTable, LightBurnOrigin.BottomRight);

        Assert.Equal(300 * PxPerMm, pixels.X, 6);
        Assert.Equal(200 * PxPerMm, pixels.Y, 6);
    }

    // ---- what each kind of layer does ----

    [Fact]
    public void A_Line_layer_is_cut_where_LightBurn_shows_it()
    {
        // A 20 mm square, 100 mm from the left and 50 mm up from the bottom of the workspace.
        DecodedJob job = Decoded(LbrnXml.Layer(0, type: "Cut"), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        List<PixelPoint> corners = job.CutPoints(1);

        Assert.Empty(job.Rows);
        Assert.Equal(5, corners.Count);
        Assert.Equal(Px(100) + XOffset, corners.Min(p => p.X));
        Assert.Equal(Px(120) + XOffset, corners.Max(p => p.X));
        Assert.Equal(Px(TableH - 70), corners.Min(p => p.Y));       // the top of the square is nearer the top of the table
        Assert.Equal(Px(TableH - 50), corners.Max(p => p.Y));
    }

    [Fact]
    public void A_Fill_layer_is_engraved_where_LightBurn_shows_it()
    {
        DecodedJob job = Decoded(LbrnXml.Layer(0, type: "Scan", interval: FiveHundredDpi), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);

        Assert.Empty(job.Cuts);
        Assert.InRange(left, Px(100) + XOffset - 1, Px(100) + XOffset + 1);
        Assert.InRange(right, Px(120) + XOffset - 1, Px(120) + XOffset + 1);
        Assert.InRange(top, Px(TableH - 70) - 1, Px(TableH - 70) + 1);
        Assert.InRange(bottom, Px(TableH - 50) - 1, Px(TableH - 50) + 1);
    }

    [Fact]
    public void A_file_saved_for_back_left_puts_the_same_drawing_at_the_top_of_the_table()
    {
        LaserJob job = ConvertSavedForBackLeft(LbrnXml.Layer(0), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        List<PixelPoint> corners = JobDecoder.Decode(job.Bytes).CutPoints(1);

        Assert.Equal(Px(50), corners.Min(p => p.Y));
        Assert.Equal(Px(70), corners.Max(p => p.Y));
    }

    [Fact]
    public void A_shape_inside_another_on_a_Fill_layer_makes_a_hole()
    {
        DecodedJob job = Decoded(
            LbrnXml.Layer(0, type: "Scan", interval: FiveHundredDpi),
            LbrnXml.Square(0, left: 100, bottom: 100, size: 30),
            LbrnXml.Square(0, left: 110, bottom: 110, size: 10));

        int outer = Px(130) - Px(100), inner = Px(120) - Px(110);
        int burned = job.BurnedPixels(1).Count;

        Assert.InRange(burned, outer * outer - inner * inner - 4 * outer, outer * outer - inner * inner + 4 * outer);
        Assert.DoesNotContain(new PixelPoint(Px(115) + XOffset, Px(TableH - 115)), job.BurnedPixels(1));
        Assert.Contains(new PixelPoint(Px(105) + XOffset, Px(TableH - 105)), job.BurnedPixels(1));
    }

    [Fact]
    public void Offset_Fill_is_engraved_as_a_normal_fill_and_says_so()
    {
        LaserJob job = Convert(LbrnXml.Layer(0, type: "Offset"), LbrnXml.Square(0, 100, 100, 10));

        Assert.NotEmpty(JobDecoder.Decode(job.Bytes).Rows);
        Assert.Contains("Fill*", job.Report);
        Assert.Contains("Note: Layer C00 is Offset Fill. It is engraved as a normal Fill.", job.Report);
    }

    [Fact]
    public void Open_shapes_on_a_Fill_layer_are_skipped_with_a_note()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, type: "Scan", interval: FiveHundredDpi),
            LbrnXml.Square(0, 100, 100, 10),
            LbrnXml.Path(0, LbrnXml.Corners((200, 100), (210, 100), (210, 110)), "LineOpen"));
        (_, _, int right, _) = JobDecoder.Decode(job.Bytes).EngravedBounds(1);

        Assert.Contains("Note: Layer C00: 1 open shape(s) can't be filled. Skipped.", job.Report);
        Assert.True(right < Px(150) + XOffset);
    }

    // ---- which layers take part ----

    [Fact]
    public void A_layer_with_output_off_is_left_out_with_a_note()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0), LbrnXml.Layer(1, output: false),
            LbrnXml.Square(0, 100, 100, 10), LbrnXml.Square(1, 200, 100, 10));
        DecodedJob decoded = JobDecoder.Decode(job.Bytes);

        Assert.Equal(new List<int> { 1 }, PensUsed(decoded));
        Assert.Equal(4, decoded.Cuts.Count);
        Assert.Contains("Note: Layer C01 has output switched off. Skipped.", job.Report);
    }

    [Fact]
    public void Tool_layers_are_ignored_silently()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0), LbrnXml.Layer(30, type: "Tool", name: "T1"),
            LbrnXml.Square(0, 100, 100, 10), LbrnXml.Square(30, 0, 0, 600));

        Assert.DoesNotContain("T1", job.Report);
        Assert.Equal(4, JobDecoder.Decode(job.Bytes).Cuts.Count);
    }

    [Fact]
    public void An_Image_layer_with_no_pictures_is_left_out_with_a_note()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0), LbrnXml.Layer(1, type: "Image"),
            LbrnXml.Square(0, 100, 100, 10), LbrnXml.Square(1, 200, 100, 10));

        Assert.Contains("Note: Layer C01 is an Image layer with no pictures on it. Skipped.", job.Report);
    }

    [Fact]
    public void A_layer_mode_we_have_never_seen_is_left_out_with_a_note()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0), LbrnXml.Layer(1, type: "Plasma"),
            LbrnXml.Square(0, 100, 100, 10), LbrnXml.Square(1, 200, 100, 10));

        Assert.Contains("Note: Layer C01 has an unknown mode \"Plasma\". Skipped.", job.Report);
        Assert.Equal(new List<int> { 1 }, PensUsed(JobDecoder.Decode(job.Bytes)));
    }

    [Fact]
    public void A_layer_with_nothing_drawn_on_it_does_not_use_up_a_pen()
    {
        DecodedJob job = Decoded(
            LbrnXml.Layer(0, power: 11), LbrnXml.Layer(1, power: 22), LbrnXml.Layer(2, power: 33),
            LbrnXml.Square(2, 100, 100, 10));

        Assert.Equal(33, job.Pens[0].PowerPercent);
        Assert.Equal(PenSetting.Unused, job.Pens[1]);
    }

    // ---- settings and order ----

    [Fact]
    public void Each_layer_becomes_a_pen_with_its_max_power_and_its_speed_as_a_share_of_the_lasers_top_speed()
    {
        // The laser's top speed is 1067 mm/s, so 533.5 mm/s is 50% and 21.34 mm/s is 2%.
        DecodedJob job = Decoded(
            LbrnXml.Layer(0, power: 35, speed: 533.5), LbrnXml.Layer(1, power: 100, speed: 21.34),
            LbrnXml.Square(0, 100, 100, 10), LbrnXml.Square(1, 200, 100, 10));

        Assert.Equal(new PenSetting(500, 35), job.Pens[0]);
        Assert.Equal(new PenSetting(20, 100), job.Pens[1]);
        Assert.All(job.Pens.Skip(2), pen => Assert.Equal(PenSetting.Unused, pen));
    }

    [Theory]
    [InlineData(1067, 1000)]    // the top speed is 100%
    [InlineData(100, 94)]       // LightBurn's default layer: 100 mm/s (6000 mm/min) is 9.4%
    [InlineData(10.67, 10)]
    [InlineData(1.067, 1)]      // the slowest step, 0.1%
    public void A_speed_in_mm_per_second_becomes_tenths_of_a_percent_of_1067(double mmPerSecond, int speedTenths)
    {
        LaserJob job = Convert(LbrnXml.Layer(0, speed: mmPerSecond), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(speedTenths, JobDecoder.Decode(job.Bytes).Pens[0].SpeedTenths);
        Assert.Empty(job.Warnings);
    }

    [Fact]
    public void In_LightBurns_mm_per_minute_the_report_and_notes_use_mm_per_minute_and_the_job_is_unchanged()
    {
        string[] drawing =
        [
            LbrnXml.Layer(0, speed: 100), LbrnXml.Square(0, 100, 100, 10),
            LbrnXml.Layer(1, speed: 2000, priority: 1), LbrnXml.Square(1, 200, 100, 10),
        ];
        LaserJob inMmPerSecond = Convert(drawing);
        LaserJob inMmPerMinute = LightBurnConverter.Convert(
            new LaserSettings(), LbrnReader.Parse(LbrnXml.Project(drawing)), "Test",
            new DisplayUnits(SpeedUnit.MillimetresPerMinute, DistanceUnit.Millimetres));

        Assert.Equal(inMmPerSecond.Bytes, inMmPerMinute.Bytes);
        Assert.Equal(SpeedUnit.MillimetresPerMinute, inMmPerMinute.Units.Speed);
        Assert.Contains("Pen  Name        Kind     Power  mm/min  Speed %  Passes  Work", inMmPerMinute.Report);
        Assert.Contains("  1  C00         Line        20    6000      9.4       1  cut 1 path(s)", inMmPerMinute.Report);
        Assert.Contains("Layer C01 speed 120000 mm/min is faster than the laser's top speed, 64020 mm/min. Used the top speed.",
                        inMmPerMinute.Warnings);
        Assert.Contains(inMmPerMinute.Notes, note => note.Contains("speeds in mm/min where 64020 mm/min is the laser's 100%."));
    }

    [Fact]
    public void In_inches_the_sizes_in_the_report_are_in_inches_and_the_job_is_unchanged()
    {
        string[] drawing = [LbrnXml.Layer(0, type: "Scan", interval: FiveHundredDpi), LbrnXml.Square(0, 100, 100, 50.8)];
        LaserJob inMm = Convert(drawing);
        LaserJob inInches = LightBurnConverter.Convert(
            new LaserSettings(), LbrnReader.Parse(LbrnXml.Project(drawing)), "Test",
            new DisplayUnits(SpeedUnit.InchesPerMinute, DistanceUnit.Inches));

        Assert.Equal(inMm.Bytes, inInches.Bytes);
        Assert.StartsWith("Drawing: 2 x 2 in, top-left corner at ", inInches.Placement);
        Assert.EndsWith(" in from the laser's home corner. 500 DPI.", inInches.Placement);
        Assert.Matches(@"engrave 2(\.\d+)? x 2(\.\d+)? in", inInches.Pens[0].Work);
        Assert.Contains(inInches.Notes, note => note.Contains("workspace 23.5 x 16.14 in, speeds in in/min"));
    }

    [Theory]
    [InlineData(25.4, "in", "1 in")]
    [InlineData(635, "in", "25 in")]
    [InlineData(458, "in", "18.03 in")]
    [InlineData(12.34, "mm", "12.3 mm")]
    public void Distances_are_written_in_LightBurns_units(double mm, string units, string written)
    {
        Assert.Equal(written, DistanceUnit.FromApiName(units)!.Write(mm));
    }

    [Theory]
    [InlineData("mm", "mm")]
    [InlineData("in", "in")]
    [InlineData(" Inches ", "in")]
    [InlineData("cm", null)]
    [InlineData(null, null)]
    public void Only_known_distance_unit_names_are_taken(string? name, string? label)
    {
        Assert.Equal(label, DistanceUnit.FromApiName(name)?.Label);
    }

    [Theory]
    [InlineData("in/min", "2520.5 in/min")]   // 1067 x 60 / 25.4 = 2520.47
    [InlineData("in/s", "42.01 in/s")]
    [InlineData("mm/s", "1067 mm/s")]
    public void The_top_speed_is_written_in_each_of_LightBurns_units(string units, string written)
    {
        Assert.Equal(written, SpeedUnit.FromApiName(units)!.Write(1067));
    }

    [Fact]
    public void A_speed_above_the_lasers_top_speed_is_used_as_the_top_speed_and_reported()
    {
        LaserJob job = Convert(LbrnXml.Layer(0, speed: 2000), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(1000, JobDecoder.Decode(job.Bytes).Pens[0].SpeedTenths);
        Assert.Contains("Note: Layer C00 speed 2000 mm/s is faster than the laser's top speed, 1067 mm/s. Used the top speed.", job.Report);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.4)]                                                   // sent as whole percent, so this is 0 too
    public void A_layer_at_power_0_is_refused_and_says_what_to_do(double power)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Convert(
            LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10),
            LbrnXml.Layer(1, power: power, priority: 1), LbrnXml.Square(1, 200, 100, 10)));

        Assert.StartsWith("Layer C01 has its power at 0. The laser does not turn off at 0", error.Message);
        Assert.Contains("switch off Output", error.Message);
    }

    [Fact]
    public void Every_layer_at_power_0_is_named()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Convert(
            LbrnXml.Layer(0, power: 0), LbrnXml.Square(0, 100, 100, 10),
            LbrnXml.Layer(1, power: 0, priority: 1), LbrnXml.Square(1, 200, 100, 10)));

        Assert.StartsWith("Layers C00, C01 have their power at 0.", error.Message);
    }

    [Fact]
    public void A_layer_at_power_1_is_sent() =>
        Assert.Equal(1, JobDecoder.Decode(Convert(LbrnXml.Layer(0, power: 1), LbrnXml.Square(0, 100, 100, 10)).Bytes).Pens[0].PowerPercent);

    [Fact]
    public void A_power_0_layer_that_sends_nothing_does_not_stop_the_job()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10),
            LbrnXml.Layer(1, power: 0, output: false, priority: 1), LbrnXml.Square(1, 200, 100, 10));

        Assert.NotEmpty(JobDecoder.Decode(job.Bytes).Cuts);
    }

    [Fact]
    public void A_speed_below_the_lasers_slowest_is_used_as_the_slowest_and_reported()
    {
        LaserJob job = Convert(LbrnXml.Layer(0, speed: 0.2), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(1, JobDecoder.Decode(job.Bytes).Pens[0].SpeedTenths);
        Assert.Contains("Note: Layer C00 speed 0.2 mm/s is slower than the laser can go. Used its slowest, 1.1 mm/s.", job.Report);
    }

    [Theory]
    [InlineData(1.7, 2, "Layer C00 speed 1.7 mm/s is not one the laser has. The nearest is about 2.1 mm/s, 26% faster.")]
    [InlineData(1.5, 1, "Layer C00 speed 1.5 mm/s is not one the laser has. The nearest is about 1.1 mm/s, 29% slower.")]
    [InlineData(0.6, 1, "Layer C00 speed 0.6 mm/s is not one the laser has. The nearest is about 1.1 mm/s, 78% faster.")]
    public void A_slow_speed_the_laser_has_to_round_a_long_way_is_a_warning(double speed, int speedTenths, string warning)
    {
        LaserJob job = Convert(LbrnXml.Layer(0, speed: speed), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(speedTenths, JobDecoder.Decode(job.Bytes).Pens[0].SpeedTenths);
        Assert.Contains(warning, job.Warnings);
    }

    [Theory]
    [InlineData(5.5)]
    [InlineData(10)]
    [InlineData(100)]
    [InlineData(200)]
    public void A_speed_the_laser_can_nearly_match_is_not_mentioned(double speed)
    {
        Assert.Empty(Convert(LbrnXml.Layer(0, speed: speed), LbrnXml.Square(0, 100, 100, 10)).Warnings);
    }

    [Fact]
    public void A_speed_that_rounds_to_the_slowest_step_is_not_reported()
    {
        LaserJob job = Convert(LbrnXml.Layer(0, speed: 1.0), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(1, JobDecoder.Decode(job.Bytes).Pens[0].SpeedTenths);
        Assert.Empty(job.Warnings);
    }

    [Fact]
    public void Pens_are_numbered_in_LightBurns_layer_order_not_file_order()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, priority: 2, name: "last"), LbrnXml.Layer(1, priority: 0, name: "first"),
            LbrnXml.Layer(2, priority: 1, name: "middle"),
            LbrnXml.Square(0, 100, 100, 10), LbrnXml.Square(1, 200, 100, 10), LbrnXml.Square(2, 300, 100, 10));

        Assert.Contains("  1  first", job.Report);
        Assert.Contains("  2  middle", job.Report);
        Assert.Contains("  3  last", job.Report);
        Assert.Equal(new List<int> { 1, 2, 3 }, PensUsed(JobDecoder.Decode(job.Bytes)));
    }

    [Fact]
    public void All_engraving_is_done_before_any_cutting_whatever_the_layer_order()
    {
        // The Line layer comes first in LightBurn, the Fill layer second.
        DecodedJob job = Decoded(
            LbrnXml.Layer(0, type: "Cut", priority: 0), LbrnXml.Layer(1, type: "Scan", interval: FiveHundredDpi, priority: 1),
            LbrnXml.Square(0, 100, 100, 10), LbrnXml.Square(1, 200, 100, 10));

        Assert.Equal(new List<int> { 2, 1 }, job.PenSelections);
        Assert.NotEmpty(job.RowsFor(2));
        Assert.Equal(4, job.CutsFor(1).Count());
    }

    [Fact]
    public void Passes_repeat_cuts()
    {
        DecodedJob job = Decoded(LbrnXml.Layer(0, passes: 3), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(12, job.Cuts.Count);
    }

    [Fact]
    public void Passes_repeat_engraving()
    {
        int once = Decoded(LbrnXml.Layer(0, type: "Scan", interval: FiveHundredDpi, passes: 1), LbrnXml.Square(0, 100, 100, 10)).Rows.Count;
        int twice = Decoded(LbrnXml.Layer(0, type: "Scan", interval: FiveHundredDpi, passes: 2), LbrnXml.Square(0, 100, 100, 10)).Rows.Count;

        Assert.Equal(2 * once, twice);
    }

    [Fact]
    public void Curves_are_cut_as_few_segments_as_stay_on_the_curve()
    {
        DecodedJob job = Decoded(LbrnXml.Layer(0), LbrnXml.Ellipse(0, radiusX: 10, radiusY: 10, centerX: 100, centerY: 100));
        Point2 center = new(Px(100) + XOffset, Px(TableH - 100));

        Assert.InRange(job.Cuts.Count, 30, 70);                         // 419 before D71, which made the laser crawl
        Assert.All(job.CutPoints(1), p =>
        {
            double radius = Math.Sqrt(Math.Pow(p.X - center.X, 2) + Math.Pow(p.Y - center.Y, 2));
            Assert.InRange(radius, 10 * PxPerMm - 1.5, 10 * PxPerMm + 1.5);
        });
    }

    // ---- the job and its report ----

    [Fact]
    public void The_job_is_named_after_the_file()
    {
        Assert.Equal("Test", Decoded(LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10)).Name);
    }

    [Fact]
    public void The_report_lists_each_pen_and_how_the_file_was_read()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, type: "Cut", power: 100, speed: 21.34), LbrnXml.Layer(1, type: "Scan", interval: FiveHundredDpi, power: 40, speed: 100, priority: 1),
            LbrnXml.Square(0, 100, 100, 20), LbrnXml.Square(1, 200, 100, 20));

        Assert.Contains("Pen  Name        Kind     Power    mm/s  Speed %  Passes  Work", job.Report);
        Assert.Contains("  1  C00         Line       100    21.3        2       1  cut 1 path(s)", job.Report);
        Assert.Contains("  2  C01         Fill        40     100      9.4       1  engrave 20", job.Report);
        Assert.Contains("Drawing: 120 x 20 mm, top-left corner at 100, 290 mm from the laser's home corner. 500 DPI.", job.Report);
        Assert.Contains("Note: Read as: LightBurn 2.2.02 file, origin front left (as saved in the file), workspace 597 x 410 mm, speeds in mm/s where 1067 mm/s is the laser's 100%.", job.Report);
    }

    // ---- warnings: the notes that mean "look before you send" ----

    [Fact]
    public void How_the_file_was_read_is_a_note_but_not_a_warning()
    {
        LaserJob job = Convert(LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));

        Assert.Contains(job.Notes, note => note.StartsWith("Read as: LightBurn 2.2.02 file"));
        Assert.Empty(job.Warnings);
    }

    [Fact]
    public void Skipped_and_changed_work_is_a_warning_and_every_warning_is_also_a_note()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, speed: 2000), LbrnXml.Square(0, 100, 100, 10),
            LbrnXml.Layer(1, output: false), LbrnXml.Square(1, 200, 100, 10));

        Assert.Contains("Layer C00 speed 2000 mm/s is faster than the laser's top speed, 1067 mm/s. Used the top speed.", job.Warnings);
        Assert.Contains("Layer C01 has output switched off. Skipped.", job.Warnings);
        Assert.All(job.Warnings, warning => Assert.Contains(warning, job.Notes));
        Assert.Equal(job.Warnings.Count + 1, job.Notes.Count);          // the one extra is "Read as: ..."
    }

    // ---- files from a LightBurn newer than the one this was checked with ----

    [Theory]
    [InlineData("2.2.03")]
    [InlineData("2.3.00")]
    [InlineData("2.10.0")]      // ten is more than two, whatever the text looks like
    [InlineData("3.0")]
    [InlineData("2.2.02.1")]
    public void A_newer_LightBurn_is_recognised(string version)
    {
        Assert.True(LightBurnConverter.IsNewerThanChecked(version));
    }

    [Theory]
    [InlineData("2.2.02")]
    [InlineData("2.2.2")]       // the same version written differently
    [InlineData("2.2.01")]
    [InlineData("1.7.08")]
    [InlineData("0.9.24")]
    [InlineData("2.2")]
    [InlineData("?")]
    [InlineData("")]
    [InlineData("2.x.1")]
    public void The_checked_version_older_ones_and_unreadable_ones_are_not_newer(string version)
    {
        Assert.False(LightBurnConverter.IsNewerThanChecked(version));
    }

    [Fact]
    public void A_file_from_a_newer_LightBurn_gets_a_warning_that_names_both_versions()
    {
        string xml = LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10)).Replace("AppVersion=\"2.2.02\"", "AppVersion=\"2.4.01\"");
        LaserJob job = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(xml));

        Assert.Equal(
            "This file was saved by LightBurn 2.4.01. This program has only been checked with LightBurn up to 2.2.02. " +
            "Look closely at the picture of the job before sending.", string.Join("|", job.Warnings));
    }

    // ---- the picture of the job on the table ----

    [Fact]
    public void The_picture_is_the_laser_table_with_each_shape_where_it_will_be_worked()
    {
        // Back-left origin: LightBurn's millimetres are the table's millimetres.
        LaserJob job = ConvertSavedForBackLeft(LbrnXml.Layer(0), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        JobPicture picture = job.Picture!;

        Assert.Equal(MercuryMachine.TableXmm, picture.TableWidthMm);
        Assert.Equal(MercuryMachine.TableYmm, picture.TableHeightMm);
        PictureShape shape = picture.Shapes[0];
        Assert.Equal(1, shape.Pen);
        Assert.False(shape.Filled);
        IReadOnlyList<Point2> outline = shape.Outlines[0];
        Assert.Equal(100.0, outline.Min(p => p.X), 2);
        Assert.Equal(120.0, outline.Max(p => p.X), 2);
        Assert.Equal(50.0, outline.Min(p => p.Y), 2);
        Assert.Equal(70.0, outline.Max(p => p.Y), 2);
    }

    [Fact]
    public void A_front_left_origin_shows_in_the_picture_as_the_drawing_measured_up_from_the_front()
    {
        LaserJob job = Convert(LbrnXml.Layer(0), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        IReadOnlyList<Point2> outline = job.Picture!.Shapes[0].Outlines[0];

        Assert.Equal(TableH - 70.0, outline.Min(p => p.Y), 2);
        Assert.Equal(TableH - 50.0, outline.Max(p => p.Y), 2);
    }

    [Fact]
    public void Engraved_areas_come_before_cut_lines_and_carry_the_layer_colors()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(2), LbrnXml.Square(2, 100, 100, 20),                       // C02, a cut, first in LightBurn's order
            LbrnXml.Layer(3, type: "Scan", interval: FiveHundredDpi), LbrnXml.Square(3, 200, 100, 20));        // C03, a fill

        IReadOnlyList<PictureShape> shapes = job.Picture!.Shapes;

        Assert.Equal(2, shapes.Count);
        Assert.True(shapes[0].Filled);
        Assert.Equal(new Rgb(0x00, 0xE0, 0x00), shapes[0].Color);
        Assert.False(shapes[1].Filled);
        Assert.Equal(new Rgb(0xFF, 0x00, 0x00), shapes[1].Color);
        Assert.Equal(job.Pens.Single(pen => pen.Name == "C03").Number, shapes[0].Pen);
    }

    [Fact]
    public void A_fill_with_a_hole_keeps_both_outlines_together()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, type: "Scan", interval: FiveHundredDpi),
            LbrnXml.Square(0, left: 100, bottom: 100, size: 30),
            LbrnXml.Square(0, left: 110, bottom: 110, size: 10));

        PictureShape shape = job.Picture!.Shapes.Single();

        Assert.True(shape.Filled);
        Assert.Equal(2, shape.Outlines.Count);
    }

    // ---- the origin corner: taken from the file ----

    private static LbrnProject SavedWith(bool mirrorX, bool mirrorY) =>
        LbrnReader.Parse(LbrnXml.Project(mirrorY, LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10))
                                .Replace("MirrorX=\"False\"", $"MirrorX=\"{(mirrorX ? "True" : "False")}\""));

    [Theory]
    [InlineData(false, false, LightBurnOrigin.BottomLeft)]      // seen: a device export, and files saved with no machine
    [InlineData(false, true, LightBurnOrigin.TopLeft)]          // seen: files from a back-left device
    [InlineData(true, false, LightBurnOrigin.BottomRight)]      // not seen: by the same pattern
    [InlineData(true, true, LightBurnOrigin.TopRight)]          // not seen: by the same pattern
    public void The_origin_corner_comes_from_the_files_mirror_flags(bool mirrorX, bool mirrorY, LightBurnOrigin expected)
    {
        Assert.Equal(expected, LightBurnConverter.OriginOf(SavedWith(mirrorX, mirrorY)));
    }

    [Fact]
    public void A_front_left_file_on_a_smaller_bed_is_measured_up_from_that_beds_front()
    {
        // A 12 inch deep bed: LightBurn's front edge is 304.8 mm from the back.
        LaserSettings smallBed = new() { WorkspaceWidthMm = 20 * 25.4, WorkspaceHeightMm = 12 * 25.4 };
        LaserJob job = Convert(smallBed, LbrnXml.Layer(0), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        List<PixelPoint> corners = JobDecoder.Decode(job.Bytes).CutPoints(1);

        Assert.Equal(Px(304.8 - 70), corners.Min(p => p.Y));
        Assert.Equal(Px(304.8 - 50), corners.Max(p => p.Y));
    }

    [Theory]
    [InlineData(LightBurnOrigin.BottomLeft)]
    [InlineData(LightBurnOrigin.TopLeft)]
    public void The_left_hand_corners_get_no_origin_warning(LightBurnOrigin origin)
    {
        Assert.Null(LightBurnConverter.OriginNote(origin));
    }

    [Fact]
    public void A_file_saved_for_front_left_is_measured_up_from_the_front()
    {
        // LightBurn's x is the laser's x. Its y is measured up from the front edge, and the laser
        // counts from the back, so y is turned over across the depth of the table.
        LaserJob job = Convert(LbrnXml.Layer(0), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        List<PixelPoint> corners = JobDecoder.Decode(job.Bytes).CutPoints(1);

        Assert.Equal(Px(100) + XOffset, corners.Min(p => p.X));
        Assert.Equal(Px(TableH - 70), corners.Min(p => p.Y));
        Assert.Equal(Px(TableH - 50), corners.Max(p => p.Y));
        Assert.Contains("origin front left (as saved in the file)", job.Report);
    }

    [Fact]
    public void A_file_saved_for_back_left_is_not_flipped()
    {
        // LightBurn's numbers are then the laser's own: x to the right and y toward the front,
        // both from the home corner.
        LaserJob job = ConvertSavedForBackLeft(LbrnXml.Layer(0), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        List<PixelPoint> corners = JobDecoder.Decode(job.Bytes).CutPoints(1);

        Assert.Equal(Px(100) + XOffset, corners.Min(p => p.X));
        Assert.Equal(Px(50), corners.Min(p => p.Y));
        Assert.Equal(Px(70), corners.Max(p => p.Y));
        Assert.Contains("origin back left (as saved in the file)", job.Report);
    }

    [Fact]
    public void The_job_says_which_corner_is_the_origin_in_plain_words()
    {
        LaserJob frontLeft = Convert(LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));
        LaserJob backLeft = ConvertSavedForBackLeft(LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal("LightBurn's 0, 0 is the front left corner of the table. That is how this file was saved.", frontLeft.Origin);
        Assert.Equal("LightBurn's 0, 0 is the back left corner of the table. That is how this file was saved.", backLeft.Origin);
    }

    [Theory]
    [InlineData(false, false, "front left", 0.0, TableH, true, true)]
    [InlineData(false, true, "back left", 0.0, 0.0, true, false)]
    [InlineData(true, false, "front right", TableW, TableH, false, true)]
    [InlineData(true, true, "back right", TableW, 0.0, false, false)]
    public void The_picture_marks_the_origin_corner_and_which_way_x_and_y_grow(
        bool mirrorX, bool mirrorY, string corner, double xMm, double yMm, bool xToTheRight, bool yTowardTheBack)
    {
        LaserJob job = LightBurnConverter.Convert(new LaserSettings(), SavedWith(mirrorX, mirrorY), "Test");
        OriginMark mark = job.Picture!.Origin!;

        Assert.Equal(corner, mark.Corner);
        Assert.Equal(xMm, mark.PositionMm.X, 6);
        Assert.Equal(yMm, mark.PositionMm.Y, 6);
        Assert.Equal(xToTheRight, mark.XToTheRight);
        Assert.Equal(yTowardTheBack, mark.YTowardTheBack);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_two_origins_seen_in_real_files_raise_nothing(bool mirrorY)
    {
        LaserJob job = LightBurnConverter.Convert(new LaserSettings(), SavedWith(mirrorX: false, mirrorY), "Test");

        Assert.Empty(job.Warnings);
    }

    [Theory]
    [InlineData(false, "front right")]
    [InlineData(true, "back right")]
    public void A_right_hand_origin_is_followed_but_flagged_because_no_such_file_has_been_seen(bool mirrorY, string corner)
    {
        LaserJob job = LightBurnConverter.Convert(new LaserSettings(), SavedWith(mirrorX: true, mirrorY), "Test");
        List<PixelPoint> corners = JobDecoder.Decode(job.Bytes).CutPoints(1);

        Assert.Equal(
            $"This file was saved in LightBurn with its origin at the {corner} corner. Laser Send has only been " +
            "checked with the back left and front left corners, so this one may come out mirrored. Look closely at " +
            "the picture of the job. If it is wrong, set the origin in LightBurn to a left-hand corner and save the file again.",
            string.Join("|", job.Warnings));
        Assert.Equal(Px(TableW - 110) + XOffset, corners.Min(p => p.X));     // x is measured from the right-hand edge
        Assert.Contains("Note: This file was saved in LightBurn with its origin", job.Report);
    }

    [Theory]
    [InlineData(LightBurnOrigin.TopLeft, "back left")]
    [InlineData(LightBurnOrigin.TopRight, "back right")]
    [InlineData(LightBurnOrigin.BottomLeft, "front left")]
    [InlineData(LightBurnOrigin.BottomRight, "front right")]
    public void Corners_are_named_the_way_LightBurn_shows_them(LightBurnOrigin origin, string name)
    {
        Assert.Equal(name, LightBurnConverter.CornerName(origin));
    }

    private const string TinyPng =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

    /// <summary>Two pages with LightBurn's picture: a 10 mm square on "Front", a 30 mm square on "Back".</summary>
    private static string FrontAndBack() => LbrnXml.ProjectWithPages(
        ["Front"], $"<Thumbnail Source=\"{TinyPng}\"/>", LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10),
        LbrnXml.PageGroup("Back", LbrnXml.Square(0, 200, 100, 30)));

    [Fact]
    public void Only_the_chosen_page_of_a_file_with_several_is_sent()
    {
        LaserJob front = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(FrontAndBack(), page: 0));
        LaserJob back = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(FrontAndBack(), page: 1));
        LaserJob backAlone = LightBurnConverter.Convert(new LaserSettings(),
            LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Square(0, 200, 100, 30))));

        Assert.Equal(4, JobDecoder.Decode(front.Bytes).Cuts.Count);
        Assert.Equal(backAlone.Bytes, back.Bytes);                      // the same job as a file holding only that page
        Assert.Equal("Front | Back", string.Join(" | ", back.Pages!.Names));
        Assert.Equal((1, 0), (back.Pages.Sent, back.Pages.Saved));
        Assert.Contains("Read as: LightBurn 2.2.02 file, page 2 of 2, \"Back\" only, origin", back.Report);
        Assert.Empty(back.Warnings);                                    // a chosen page is not something to check
    }

    [Fact]
    public void LightBurns_picture_is_shown_only_with_the_page_it_shows()
    {
        // The file was saved with "Front" showing, so its picture is of "Front".
        Assert.NotNull(LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(FrontAndBack(), page: 0)).Thumbnail);
        Assert.Null(LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(FrontAndBack(), page: 1)).Thumbnail);
    }

    [Fact]
    public void A_file_with_one_page_says_nothing_about_pages()
    {
        LaserJob job = LightBurnConverter.Convert(new LaserSettings(),
            LbrnReader.Parse(LbrnXml.ProjectWithPages(["Page 1"], LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10))));

        Assert.Null(job.Pages);
        Assert.DoesNotContain("page", job.Report.Split(Environment.NewLine).Single(line => line.Contains("Read as:")));
    }

    [Fact]
    public void An_empty_page_is_refused_by_name()
    {
        string xml = LbrnXml.ProjectWithPages(["Front", "Back"], LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(xml, page: 1)));

        Assert.Equal("There is nothing to cut or engrave on page 2 of 2, \"Back\". Choose another page.", error.Message);
    }

    [Fact]
    public void Pages_stored_in_a_way_not_seen_are_still_refused()
    {
        string xml = LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10))
            .Replace(" FormatVersion=\"1\"", " FormatVersion=\"1\" Page0Name=\"A\" Page1Name=\"B\"");

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(xml)));

        Assert.StartsWith("This LightBurn file has pages (A, B) stored in a way Laser Send has not seen before", error.Message);
    }

    [Fact]
    public void A_file_with_one_page_or_none_listed_converts_as_before()
    {
        string onePage = LbrnXml.ProjectWithPages(["Page 1"], LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));
        string noPages = LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));

        byte[] fromOnePage = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(onePage)).Bytes;
        byte[] fromNoPages = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(noPages)).Bytes;

        Assert.Equal(fromNoPages, fromOnePage);
    }

    [Fact]
    public void A_file_saved_with_no_machine_chosen_gets_a_warning()
    {
        string xml = LbrnXml.ProjectSavedFor("No Machine", LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));
        LaserJob job = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(xml));

        Assert.Contains(job.Notes, note => note.StartsWith("This file was saved with no machine chosen in LightBurn."));
        Assert.Contains("Note: This file was saved with no machine chosen in LightBurn.", job.Report);
    }

    [Theory]
    [InlineData("Mercury")]
    [InlineData("GCC LaserPro")]
    public void A_file_saved_for_a_named_machine_gets_no_such_warning(string deviceName)
    {
        string xml = LbrnXml.ProjectSavedFor(deviceName, LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));
        LaserJob job = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(xml));

        Assert.DoesNotContain("no machine chosen", job.Report);
    }

    [Fact]
    public void A_file_that_does_not_name_its_machine_gets_no_such_warning()
    {
        // Older LightBurn versions did not write the device name.
        Assert.DoesNotContain("no machine chosen", Convert(LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10)).Report);
    }

    [Fact]
    public void Notes_from_the_reader_reach_the_report()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10),
            """<Shape Type="Bitmap" CutIndex="0" W="10" H="10" Data="AAAA"/>""");

        Assert.Contains("Note: Skipped 1 picture(s) that could not be read", job.Report);
    }

    // ---- refusals ----

    [Fact]
    public void A_drawing_that_leaves_the_table_is_refused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => Convert(LbrnXml.Layer(0), LbrnXml.Square(0, left: 630, bottom: 100, size: 20)));

        Assert.Contains($"off the {TableW} x {TableH} mm bed", error.Message);
    }

    [Fact]
    public void A_file_with_nothing_to_do_is_refused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => Convert(LbrnXml.Layer(0, output: false), LbrnXml.Square(0, 100, 100, 10)));

        Assert.Contains("Nothing to do", error.Message);
    }

    [Fact]
    public void Sixteen_layers_fit_in_a_job()
    {
        List<string> elements = [];
        for (int i = 0; i < 16; i++)
        {
            elements.Add(LbrnXml.Layer(i, priority: i));
            elements.Add(LbrnXml.Square(i, left: 10 + i * 20, bottom: 100, size: 10));
        }

        Assert.Equal(Enumerable.Range(1, 16).ToList(), PensUsed(Decoded([.. elements])));
    }

    [Fact]
    public void Seventeen_layers_are_refused()
    {
        List<string> elements = [];
        for (int i = 0; i < 17; i++)
        {
            elements.Add(LbrnXml.Layer(i, priority: i));
            elements.Add(LbrnXml.Square(i, left: 10 + i * 20, bottom: 100, size: 10));
        }

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Convert([.. elements]));
        Assert.Contains("The laser can hold 16 in one job", error.Message);
    }

    // ---- cut order, from LightBurn's Optimization Settings ----

    /// <summary>A layer's outline drawn first, with a hole inside it on the same layer.</summary>
    private static readonly string[] PartWithHole =
    [
        LbrnXml.Layer(0),
        LbrnXml.Square(0, left: 100, bottom: 50, size: 40),
        LbrnXml.Square(0, left: 115, bottom: 65, size: 10),
    ];

    /// <summary>Page x where the first cut starts, in pixels.</summary>
    private static int FirstCutX(params string[] elements) => Decoded(elements).Cuts[0].From.X - XOffset;

    [Fact]
    public void A_hole_is_cut_before_its_outline_when_the_file_says_inner_shapes_first()
    {
        Assert.Equal(Px(115), FirstCutX([.. PartWithHole, LbrnXml.OptimizationSettings(innerToOuter: true)]));
        Assert.Equal(Px(115), FirstCutX(PartWithHole));                 // a file that does not say: LightBurn's default
    }

    [Fact]
    public void With_inner_shapes_first_off_the_outline_goes_first_and_is_flagged()
    {
        LaserJob job = Convert([.. PartWithHole, LbrnXml.OptimizationSettings(innerToOuter: false)]);

        Assert.Equal(Px(100), JobDecoder.Decode(job.Bytes).Cuts[0].From.X - XOffset);
        Assert.Contains(job.Warnings, w => w.Contains("Cut inner shapes first"));
    }

    [Fact]
    public void With_order_by_layer_off_an_inner_layer_is_cut_before_the_outline_layer()
    {
        string[] twoLayers =
        [
            LbrnXml.Layer(0, name: "Cut"), LbrnXml.Layer(1, name: "Score", priority: 1),
            LbrnXml.Square(0, left: 100, bottom: 50, size: 40),
            LbrnXml.Square(1, left: 115, bottom: 65, size: 10),
        ];

        Assert.Equal(Px(100), FirstCutX([.. twoLayers, LbrnXml.OptimizationSettings(byLayer: 0)]));
        Assert.Equal(Px(115), FirstCutX([.. twoLayers, LbrnXml.OptimizationSettings(byLayer: -1)]));
        Assert.Contains(Convert(twoLayers).Warnings, w => w.Contains("drag Score above Cut"));
    }
}
