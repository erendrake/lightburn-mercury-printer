using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

public class LightBurnConverterTests
{
    private const int XOffset = 490;
    private const double PxPerMm = 500 / 25.4;

    /// <summary>The line interval that makes a Fill layer run at 500 DPI, the scale these tests measure in (D50).</summary>
    private const double FiveHundredDpi = 0.0508;

    private static LaserJob Convert(LaserSettings settings, params string[] elements) =>
        LightBurnConverter.Convert(settings, LbrnReader.Parse(LbrnXml.Project(elements)), "Test");

    /// <summary>
    /// Most tests here place shapes the way a LightBurn device with a front-left origin does
    /// (y measured up from the front edge), so they say so. The default is back left.
    /// </summary>
    private static LaserSettings FrontLeft() => new() { LightBurnOrigin = "bottomLeft" };

    private static LaserJob Convert(params string[] elements) => Convert(FrontLeft(), elements);

    private static DecodedJob Decoded(params string[] elements) => JobDecoder.Decode(Convert(elements).Bytes);

    private static int Px(double mm) => (int)Math.Round(mm * PxPerMm);

    /// <summary>The pens in the order they were first selected. (A cut-only job selects its first pen twice.)</summary>
    private static List<int> PensUsed(DecodedJob job) => job.PenSelections.Distinct().ToList();

    // ---- the origin setting ----

    [Theory]
    [InlineData("bottomLeft", LightBurnOrigin.BottomLeft)]
    [InlineData("topLeft", LightBurnOrigin.TopLeft)]
    [InlineData("bottomRight", LightBurnOrigin.BottomRight)]
    [InlineData("topRight", LightBurnOrigin.TopRight)]
    [InlineData("Bottom-Left", LightBurnOrigin.BottomLeft)]
    [InlineData("TOP RIGHT", LightBurnOrigin.TopRight)]
    public void ParseOrigin_accepts_the_four_corners_however_they_are_typed(string text, LightBurnOrigin expected)
    {
        Assert.Equal(expected, LightBurnConverter.ParseOrigin(text));
    }

    [Theory]
    [InlineData("middle")]
    [InlineData("")]
    [InlineData("1")]
    public void ParseOrigin_rejects_anything_else(string text)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => LightBurnConverter.ParseOrigin(text));

        Assert.Contains("lightBurnOrigin must be", error.Message);
    }

    [Theory]
    [InlineData(LightBurnOrigin.BottomLeft, 10, 458 - 20)]
    [InlineData(LightBurnOrigin.TopLeft, 10, 20)]
    [InlineData(LightBurnOrigin.BottomRight, 635 - 10, 458 - 20)]
    [InlineData(LightBurnOrigin.TopRight, 635 - 10, 20)]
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
        Assert.Equal(Px(458 - 70), corners.Min(p => p.Y));       // the top of the square is nearer the top of the table
        Assert.Equal(Px(458 - 50), corners.Max(p => p.Y));
    }

    [Fact]
    public void A_Fill_layer_is_engraved_where_LightBurn_shows_it()
    {
        DecodedJob job = Decoded(LbrnXml.Layer(0, type: "Scan", interval: FiveHundredDpi), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);

        Assert.Empty(job.Cuts);
        Assert.InRange(left, Px(100) + XOffset - 1, Px(100) + XOffset + 1);
        Assert.InRange(right, Px(120) + XOffset - 1, Px(120) + XOffset + 1);
        Assert.InRange(top, Px(458 - 70) - 1, Px(458 - 70) + 1);
        Assert.InRange(bottom, Px(458 - 50) - 1, Px(458 - 50) + 1);
    }

    [Fact]
    public void A_top_left_origin_puts_the_same_drawing_at_the_top_of_the_table()
    {
        LaserSettings settings = new() { LightBurnOrigin = "topLeft" };
        LaserJob job = Convert(settings, LbrnXml.Layer(0), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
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
        Assert.DoesNotContain(new PixelPoint(Px(115) + XOffset, Px(458 - 115)), job.BurnedPixels(1));
        Assert.Contains(new PixelPoint(Px(105) + XOffset, Px(458 - 105)), job.BurnedPixels(1));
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
    public void Image_layers_are_left_out_with_a_note()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0), LbrnXml.Layer(1, type: "Image"),
            LbrnXml.Square(0, 100, 100, 10), LbrnXml.Square(1, 200, 100, 10));

        Assert.Contains("Note: Layer C01 is an Image layer. Skipped.", job.Report);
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
            FrontLeft(), LbrnReader.Parse(LbrnXml.Project(drawing)), "Test",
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
            FrontLeft(), LbrnReader.Parse(LbrnXml.Project(drawing)), "Test",
            new DisplayUnits(SpeedUnit.InchesPerMinute, DistanceUnit.Inches));

        Assert.Equal(inMm.Bytes, inInches.Bytes);
        Assert.StartsWith("Drawing: 2 x 2 in, top-left corner at ", inInches.Placement);
        Assert.EndsWith(" in from the laser's home corner. 500 DPI.", inInches.Placement);
        Assert.Matches(@"engrave 2(\.\d+)? x 2(\.\d+)? in", inInches.Pens[0].Work);
        Assert.Contains(inInches.Notes, note => note.Contains("workspace 25 x 18.03 in, speeds in in/min"));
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

    [Fact]
    public void A_speed_below_the_lasers_slowest_is_used_as_the_slowest_and_reported()
    {
        LaserJob job = Convert(LbrnXml.Layer(0, speed: 0.2), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(1, JobDecoder.Decode(job.Bytes).Pens[0].SpeedTenths);
        Assert.Contains("Note: Layer C00 speed 0.2 mm/s is slower than the laser can go. Used its slowest, 1.1 mm/s.", job.Report);
    }

    [Fact]
    public void A_speed_that_rounds_to_the_slowest_step_is_not_reported()
    {
        LaserJob job = Convert(LbrnXml.Layer(0, speed: 0.9), LbrnXml.Square(0, 100, 100, 10));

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
    public void Curves_are_cut_as_many_short_segments_that_stay_on_the_curve()
    {
        DecodedJob job = Decoded(LbrnXml.Layer(0), LbrnXml.Ellipse(0, radiusX: 10, radiusY: 10, centerX: 100, centerY: 100));
        Point2 center = new(Px(100) + XOffset, Px(458 - 100));

        Assert.True(job.Cuts.Count > 100);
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
        Assert.Contains("Drawing: 120 x 20 mm, top-left corner at 100, 338 mm from the laser's home corner. 500 DPI.", job.Report);
        Assert.Contains("Note: Read as: LightBurn 2.2.02 file, origin bottomLeft, workspace 635 x 458 mm, speeds in mm/s where 1067 mm/s is the laser's 100%.", job.Report);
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
        LaserJob job = LightBurnConverter.Convert(FrontLeft(), LbrnReader.Parse(xml));

        Assert.Equal(
            "This file was saved by LightBurn 2.4.01. This program has only been checked with LightBurn up to 2.2.02. " +
            "Look closely at the picture of the job before sending.", string.Join("|", job.Warnings));
    }

    // ---- the picture of the job on the table ----

    [Fact]
    public void The_picture_is_the_laser_table_with_each_shape_where_it_will_be_worked()
    {
        // Back-left origin: LightBurn's millimetres are the table's millimetres.
        LaserJob job = Convert(new LaserSettings { LightBurnOrigin = "topLeft" }, LbrnXml.Layer(0), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        JobPicture picture = job.Picture!;

        Assert.Equal(635.0, picture.TableWidthMm);
        Assert.Equal(458.0, picture.TableHeightMm);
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

        Assert.Equal(458 - 70.0, outline.Min(p => p.Y), 2);
        Assert.Equal(458 - 50.0, outline.Max(p => p.Y), 2);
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

    // ---- the origin corner: the setting against what the file was saved for ----

    [Fact]
    public void By_default_drawings_are_read_from_the_back_left_corner()
    {
        // LightBurn's numbers are then the laser's own: x to the right and y toward the front,
        // both from the home corner. Nothing is flipped.
        LaserJob job = Convert(new LaserSettings(), LbrnXml.Layer(0), LbrnXml.Square(0, left: 100, bottom: 50, size: 20));
        List<PixelPoint> corners = JobDecoder.Decode(job.Bytes).CutPoints(1);

        Assert.Equal(Px(100) + XOffset, corners.Min(p => p.X));
        Assert.Equal(Px(50), corners.Min(p => p.Y));
        Assert.Equal(Px(70), corners.Max(p => p.Y));
        Assert.Contains("origin topLeft", job.Report);
    }

    private static LbrnProject SavedWith(bool mirrorX, bool mirrorY) =>
        LbrnReader.Parse(LbrnXml.Project(mirrorY, LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10))
                                .Replace("MirrorX=\"False\"", $"MirrorX=\"{(mirrorX ? "True" : "False")}\""));

    [Theory]
    [InlineData(false, false, LightBurnOrigin.BottomLeft)]      // saved for front left, read as front left
    [InlineData(false, true, LightBurnOrigin.TopLeft)]          // saved for another corner, read as another corner
    [InlineData(true, false, LightBurnOrigin.TopLeft)]          // which flag means which corner is not checked
    [InlineData(true, true, LightBurnOrigin.TopRight)]
    [InlineData(false, true, LightBurnOrigin.BottomRight)]
    public void A_file_that_agrees_with_the_setting_gets_no_origin_warning(bool mirrorX, bool mirrorY, LightBurnOrigin origin)
    {
        Assert.Null(LightBurnConverter.OriginNote(SavedWith(mirrorX, mirrorY), origin));
    }

    [Fact]
    public void A_file_saved_for_front_left_but_read_from_back_left_gets_a_warning()
    {
        string? note = LightBurnConverter.OriginNote(SavedWith(mirrorX: false, mirrorY: false), LightBurnOrigin.TopLeft);

        Assert.Equal(
            "This file was saved in LightBurn with its origin at the front left corner, but Laser Send reads drawings " +
            "from the back left corner. It may come out flipped. Open it in LightBurn with the laser chosen as the " +
            "device, check how it looks, and save it again.", note);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void A_file_saved_for_another_corner_but_read_from_front_left_gets_a_warning(bool mirrorX, bool mirrorY)
    {
        string? note = LightBurnConverter.OriginNote(SavedWith(mirrorX, mirrorY), LightBurnOrigin.BottomLeft);

        Assert.NotNull(note);
        Assert.Contains("origin at a corner other than front left", note);
        Assert.Contains("from the front left corner", note);
    }

    [Fact]
    public void The_origin_warning_reaches_the_report()
    {
        // LbrnXml.Project has no mirror flags: saved for front left. The default setting is back left.
        LaserJob job = Convert(new LaserSettings(), LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));

        Assert.Contains("Note: This file was saved in LightBurn with its origin at the front left corner", job.Report);
        Assert.DoesNotContain("origin at", Convert(LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10)).Report);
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

    [Fact]
    public void A_file_with_more_than_one_page_is_refused_and_the_pages_are_named()
    {
        string xml = LbrnXml.ProjectWithPages(["Front", "Back"], LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10));

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(xml)));

        Assert.StartsWith("This LightBurn file has 2 pages (Front, Back).", error.Message);
        Assert.Contains("Put the work you want to send in a file that has a single page.", error.Message);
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

        Assert.Contains("Note: Skipped 1 image(s)", job.Report);
    }

    // ---- refusals ----

    [Fact]
    public void A_drawing_that_leaves_the_table_is_refused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => Convert(LbrnXml.Layer(0), LbrnXml.Square(0, left: 630, bottom: 100, size: 20)));

        Assert.Contains("off the 635 x 458 mm table", error.Message);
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

    [Fact]
    public void A_bad_origin_setting_is_refused_before_anything_else()
    {
        LaserSettings settings = new() { LightBurnOrigin = "sideways" };

        Assert.Throws<InvalidOperationException>(() => Convert(settings, LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10)));
    }
}
