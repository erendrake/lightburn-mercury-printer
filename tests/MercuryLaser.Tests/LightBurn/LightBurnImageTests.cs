using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

/// <summary>LightBurn Image layers: pictures engraved as dots. The jobs are decoded to see where the laser burns.</summary>
public class LightBurnImageTests
{
    private const int XOffset = 490;
    private const double PxPerMm = 500 / 25.4;
    private const double TableH = MercuryMachine.TableYmm;

    private static LaserJob Convert(params string[] elements) =>
        LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(LbrnXml.Project(elements)), "Test");

    private static DecodedJob Decoded(params string[] elements) => JobDecoder.Decode(Convert(elements).Bytes);

    private static int Px(double mm) => (int)Math.Round(mm * PxPerMm);

    /// <summary>A black picture, 20 x 10 mm, centred on (100, 50), on an Image layer at 500 DPI.</summary>
    private static string[] BlackPicture(string mode = "stucki") =>
        [LbrnXml.ImageLayer(0, mode: mode, dpi: 500), LbrnXml.Bitmap(0, PngWriter.Solid(40, 20, 0), 20, 10, "1 0 0 1 100 50")];

    [Fact]
    public void A_picture_is_engraved_where_LightBurn_shows_it()
    {
        DecodedJob job = Decoded(BlackPicture());
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);

        Assert.Empty(job.Cuts);
        Assert.InRange(left, Px(90) + XOffset - 1, Px(90) + XOffset + 1);
        Assert.InRange(right, Px(110) + XOffset - 2, Px(110) + XOffset);
        Assert.InRange(top, Px(TableH - 55) - 1, Px(TableH - 55) + 1);         // the picture's top is nearer the back
        Assert.InRange(bottom, Px(TableH - 45) - 2, Px(TableH - 45));
    }

    [Fact]
    public void A_black_picture_burns_its_whole_area()
    {
        DecodedJob job = Decoded(BlackPicture());
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);

        Assert.Equal((right - left + 1) * (bottom - top + 1), job.BurnedPixels(1).Count);
    }

    [Fact]
    public void The_first_stored_row_is_engraved_toward_the_front()
    {
        // Stored top row black, bottom row white. LightBurn puts the first stored row at the low-Y edge,
        // which with the origin at front left is the front of the table (seen in DEgg.lbrn2).
        // Threshold keeps the edge sharp where the two blown-up pixels blend.
        byte[] png = PngWriter.Gray([[0, 0, 0, 0], [255, 255, 255, 255]]);
        DecodedJob job = Decoded(LbrnXml.ImageLayer(0, mode: "threshold", dpi: 500), LbrnXml.Bitmap(0, png, 20, 10, "1 0 0 1 100 50"));
        (_, int top, _, int bottom) = job.EngravedBounds(1);

        Assert.InRange(top, Px(TableH - 50) - 2, Px(TableH - 50) + 2);
        Assert.InRange(bottom, Px(TableH - 45) - 2, Px(TableH - 45));
    }

    [Fact]
    public void A_picture_flipped_in_LightBurn_is_engraved_flipped()
    {
        // Left half black. A negative X scale (seen in a LightBurn 0.9.24 file) puts it on the right.
        byte[] png = PngWriter.Gray([[0, 0, 255, 255], [0, 0, 255, 255]]);
        DecodedJob job = Decoded(LbrnXml.ImageLayer(0, mode: "threshold", dpi: 500), LbrnXml.Bitmap(0, png, 20, 10, "-1 0 0 1 100 50"));
        (int left, _, int right, _) = job.EngravedBounds(1);

        Assert.InRange(left, Px(100) + XOffset - 2, Px(100) + XOffset + 2);
        Assert.InRange(right, Px(110) + XOffset - 2, Px(110) + XOffset);
    }

    [Fact]
    public void Middle_gray_burns_about_half_of_the_area()
    {
        DecodedJob job = Decoded(LbrnXml.ImageLayer(0, dpi: 500), LbrnXml.Bitmap(0, PngWriter.Solid(40, 20, 128), 20, 10, "1 0 0 1 100 50"));
        double area = 20 * PxPerMm * 10 * PxPerMm;

        Assert.InRange(job.BurnedPixels(1).Count / area, 0.40, 0.55);
    }

    [Fact]
    public void The_layer_becomes_a_pen_with_its_power_and_speed()
    {
        LaserJob job = Convert(
            LbrnXml.ImageLayer(0, power: 35, speed: 200, dpi: 500, name: "Photo"),
            LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"));

        PenSummary pen = Assert.Single(job.Pens);
        Assert.Equal("Photo", pen.Name);
        Assert.Equal("Image", pen.Kind);
        Assert.Equal(35, pen.Power);
        Assert.Equal(200, pen.SpeedMmPerSecond);
        Assert.StartsWith("engrave", pen.Work);
    }

    [Fact]
    public void Each_pass_engraves_the_picture_again()
    {
        DecodedJob once = Decoded(LbrnXml.ImageLayer(0, dpi: 500), LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"));
        DecodedJob twice = Decoded(LbrnXml.ImageLayer(0, dpi: 500, passes: 2), LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"));

        Assert.Equal(once.Rows.Count * 2, twice.Rows.Count);
    }

    [Fact]
    public void A_picture_and_a_fill_go_out_as_two_pens()
    {
        DecodedJob job = Decoded(
            LbrnXml.Layer(0, type: "Scan", interval: 0.0508), LbrnXml.Rect(0, 10, 10, 50, 50),
            LbrnXml.ImageLayer(1, dpi: 500, priority: 1), LbrnXml.Bitmap(1, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"));

        Assert.NotEmpty(job.BurnedPixels(1));
        Assert.NotEmpty(job.BurnedPixels(2));
        Assert.True(job.EngravedBounds(2).Left > job.EngravedBounds(1).Right);
    }

    // ---- resolution (D50) ----

    [Theory]
    [InlineData(500.0, 500)]
    [InlineData(1000.0, 1000)]
    [InlineData(null, 250)]                               // LightBurn's default, 254 DPI
    public void The_Image_layers_DPI_sets_the_jobs(double? dpi, int expected)
    {
        LaserJob job = Convert(LbrnXml.ImageLayer(0, dpi: dpi), LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"));

        Assert.Contains($"{expected} DPI.", job.Placement);
    }

    [Fact]
    public void The_resolution_note_calls_an_Image_layers_setting_its_DPI()
    {
        LaserJob job = Convert(LbrnXml.ImageLayer(0, dpi: 500), LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"));

        Assert.Contains("Resolution 500 DPI, from layer C00's DPI (500).", job.Report);
    }

    [Fact]
    public void A_fill_and_a_picture_share_the_finer_resolution()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, type: "Scan"), LbrnXml.Rect(0, 10, 10, 50, 50),
            LbrnXml.ImageLayer(1, dpi: 500), LbrnXml.Bitmap(1, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"));

        Assert.Contains("500 DPI.", job.Placement);
        Assert.Contains(job.Warnings, w => w.Contains("C00 (254 DPI) will be engraved at 500 DPI"));
    }

    // ---- Image Modes ----

    [Theory]
    [InlineData("threshold")]
    [InlineData("ordered")]
    [InlineData("dithered")]
    [InlineData("jarvis")]
    [InlineData("stucki")]
    [InlineData("atkinson")]
    [InlineData("Stucki")]
    public void The_dot_modes_are_engraved_without_a_note(string mode)
    {
        LaserJob job = Convert(BlackPicture(mode));

        Assert.Single(job.Pens);
        Assert.DoesNotContain(job.Warnings, w => w.Contains("Image Mode") || w.Contains("Grayscale"));
    }

    [Fact]
    public void Grayscale_burns_darker_parts_deeper()
    {
        // Four 5 mm columns: white, light, dark, black. Power 50, so black is level 99 of 199 (seen in a captured job).
        byte[] png = PngWriter.Gray([[255, 170, 85, 0], [255, 170, 85, 0]]);
        DecodedJob job = Decoded(LbrnXml.ImageLayer(0, mode: "grayscale", power: 50, dpi: 500), LbrnXml.Bitmap(0, png, 20, 10, "1 0 0 1 100 50"));
        DecodedRow row = job.Rows[job.Rows.Count / 2];
        int LevelAt(double mm) => row.Pixels[Px(mm) + XOffset - row.Left];

        Assert.Contains("ESC%D", job.Commands);
        Assert.DoesNotContain("ESC%A", job.Commands);
        Assert.InRange(LevelAt(97.5), 32, 34);
        Assert.InRange(LevelAt(102.5), 65, 67);
        Assert.Equal(99, LevelAt(109));
        Assert.Equal(99, row.Pixels.Max());
    }

    [Fact]
    public void Grayscale_burns_white_at_Min_Power()
    {
        DecodedJob job = Decoded(
            LbrnXml.ImageLayer(0, mode: "grayscale", power: 50, dpi: 500, extra: """<minPower Value="10"/>"""),
            LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 255), 20, 10, "1 0 0 1 100 50"));

        Assert.Equal(20, job.Rows[5].Pixels.Max());           // 10% of 199
    }

    [Fact]
    public void A_fill_in_a_Grayscale_job_burns_at_its_full_power()
    {
        DecodedJob job = Decoded([
            .. BlackPicture("grayscale"),
            LbrnXml.Layer(1, type: "Scan", power: 100, interval: 0.0508, priority: 1), LbrnXml.Rect(1, 10, 10, 200, 50)]);

        Assert.DoesNotContain("ESC%A", job.Commands);
        Assert.All(job.RowsFor(2), row => Assert.Equal([0, 199], row.Pixels.Distinct().Order().ToArray()));
        Assert.InRange(job.EngravedBounds(2).Left, Px(195) + XOffset - 1, Px(195) + XOffset + 1);
    }

    [Fact]
    public void Grayscale_has_no_warning_now_that_it_has_been_engraved()
    {
        Assert.DoesNotContain(Convert(BlackPicture("grayscale")).Warnings, w => w.Contains("Grayscale") || w.Contains("scrap"));
    }

    [Fact]
    public void Grayscale_pictures_engrave_front_first_when_the_job_does()
    {
        LaserSettings frontToBack = new() { EngraveOrder = EngraveOrder.FrontToBack };
        string file = LbrnXml.Project(
            LbrnXml.ImageLayer(0, mode: "grayscale", power: 50, dpi: 500),
            LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 20, 10, "1 0 0 1 100 50"),
            LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 128), 20, 10, "1 0 0 1 100 150"));

        DecodedJob job = JobDecoder.Decode(LightBurnConverter.Convert(frontToBack, LbrnReader.Parse(file), "Test").Bytes);

        Assert.All(job.Rows, row => Assert.True(row.Gray));
        Assert.Equal(job.Rows.Select(r => r.Y).OrderDescending(), job.Rows.Select(r => r.Y));
        Assert.Equal(99, job.Rows[0].Pixels.Max());           // the black one is at the front
    }

    [Fact]
    public void Grayscale_front_to_back_goes_front_first_across_layers_and_burns_the_same_picture()
    {
        // One layer has pictures at the front and the back, the other one between them. Front first
        // only works out if the blank rows between a layer's pictures are found and split at.
        string file = LbrnXml.Project(
            LbrnXml.ImageLayer(0, mode: "grayscale", power: 50, dpi: 500),
            LbrnXml.ImageLayer(1, mode: "grayscale", power: 50, dpi: 500),
            LbrnXml.Bitmap(0, PngWriter.Gray([[0, 85, 170, 255], [255, 170, 85, 0]]), 20, 10, "1 0 0 1 100 50"),
            LbrnXml.Bitmap(1, PngWriter.Solid(4, 4, 128), 20, 10, "1 0 0 1 100 100"),
            LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 20, 10, "1 0 0 1 100 150"));
        DecodedJob JobIn(EngraveOrder order) => JobDecoder.Decode(
            LightBurnConverter.Convert(new LaserSettings { EngraveOrder = order }, LbrnReader.Parse(file), "Test").Bytes);

        DecodedJob frontToBack = JobIn(EngraveOrder.FrontToBack);

        Assert.Equal([1, 2, 1], frontToBack.Rows.Select(r => r.Pen).Where((pen, i) => i == 0 || pen != frontToBack.Rows[i - 1].Pen));
        JobAssert.SmokeNeverCrossesFinishedWork(frontToBack);
        Assert.Equal(BurnLevels(JobIn(EngraveOrder.BackToFront)), BurnLevels(frontToBack));
    }

    /// <summary>Every burned pixel of a 3D mode job with its pen and level, in an order that does not depend on when it was burned.</summary>
    private static List<(int Y, int X, int Pen, byte Level)> BurnLevels(DecodedJob job) =>
        [.. job.Rows.SelectMany(row => row.BurnedXs().Select(x => (row.Y, x, row.Pen, row.Pixels[x - row.Left]))).Order()];

    [Fact]
    public void Pictures_on_a_page_that_is_not_sent_are_left_out()
    {
        string file = LbrnXml.ProjectWithPages(
            ["One", "Two"],
            LbrnXml.ImageLayer(0, mode: "threshold", power: 50, dpi: 500),
            LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 20, 10, "1 0 0 1 100 50"));

        Assert.Single(LbrnReader.Parse(file).Layers[0].Images);
        Assert.Empty(LbrnReader.Parse(LbrnXml.SavedOnPage(file, 1)).Layers[0].Images);
    }

    [Fact]
    public void An_Image_Mode_we_cannot_do_is_skipped_with_a_note_naming_it()
    {
        LaserJob job = Convert([.. BlackPicture("newsprint"), LbrnXml.Layer(1), LbrnXml.Square(1, 200, 100, 10)]);

        Assert.Single(job.Pens);
        Assert.Contains(job.Warnings, w => w.Contains("uses the Image Mode \"newsprint\", which Laser Send cannot engrave"));
    }

    [Fact]
    public void A_layer_that_does_not_say_its_Image_Mode_is_engraved_with_Jarvis_and_a_note()
    {
        LaserJob job = Convert(LbrnXml.ImageLayer(0, mode: null, dpi: 500), LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"));

        Assert.Single(job.Pens);
        Assert.Contains(job.Warnings, w => w.Contains("does not say which Image Mode") && w.Contains("Jarvis"));
    }

    [Fact]
    public void An_Image_layer_with_only_pictures_that_cannot_be_used_leaves_nothing_to_do()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Convert(BlackPicture("newsprint")));

        Assert.StartsWith("Nothing to do", error.Message);
    }

    // ---- notes ----

    [Fact]
    public void Adjusted_pictures_get_a_note_that_the_match_is_not_exact()
    {
        LaserJob job = Convert(
            LbrnXml.ImageLayer(0, dpi: 500),
            LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 100), 10, 10, "1 0 0 1 100 50",
                           """Gamma="1" Contrast="25" Brightness="0" EnhanceAmount="0" EnhanceRadius="0" EnhanceDenoise="0" """));

        Assert.Contains(job.Warnings, w => w.Contains("brightness, contrast or gamma changed"));
    }

    [Fact]
    public void Enhance_gets_a_note_that_it_was_not_done()
    {
        LaserJob job = Convert(
            LbrnXml.ImageLayer(0, dpi: 500),
            LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50",
                           """Gamma="1" Contrast="0" Brightness="0" EnhanceAmount="40" EnhanceRadius="2" EnhanceDenoise="0" """));

        Assert.Contains(job.Warnings, w => w.Contains("Enhance turned on"));
    }

    [Fact]
    public void Unadjusted_pictures_in_a_front_left_file_need_no_notes_beyond_the_reading()
    {
        LaserJob job = Convert(BlackPicture());

        Assert.Empty(job.Warnings);
    }

    [Fact]
    public void Pictures_in_a_file_saved_for_another_corner_get_a_warning()
    {
        string xml = LbrnXml.Project(mirrorY: true, BlackPicture());
        LaserJob job = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(xml), "Test");

        Assert.Contains(job.Warnings, w => w.Contains("back left corner") && w.Contains("upside down"));
    }

    [Fact]
    public void Pictures_on_a_layer_that_is_not_an_Image_layer_are_skipped_with_a_note()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 10),
            LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"));

        Assert.Empty(JobDecoder.Decode(job.Bytes).Rows);
        Assert.Contains(job.Warnings, w => w.Contains("1 picture(s) on it, but it is not an Image layer"));
    }

    [Fact]
    public void An_Image_layer_with_output_off_is_skipped_with_a_note()
    {
        LaserJob job = Convert(
            LbrnXml.ImageLayer(0, output: false), LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 10, 10, "1 0 0 1 100 50"),
            LbrnXml.Layer(1), LbrnXml.Square(1, 200, 100, 10));

        Assert.Contains("Layer C00 has output switched off. Skipped.", job.Warnings);
    }

    // ---- the picture of the job ----

    [Fact]
    public void The_picture_of_the_job_shows_the_area_the_picture_covers()
    {
        LaserJob job = Convert(BlackPicture());

        PictureShape shape = Assert.Single(job.Picture!.Shapes);
        Assert.True(shape.Filled);
        IReadOnlyList<Point2> outline = Assert.Single(shape.Outlines);
        Assert.Equal(90, outline.Min(p => p.X), 6);
        Assert.Equal(110, outline.Max(p => p.X), 6);
        Assert.Equal(TableH - 55, outline.Min(p => p.Y), 6);
        Assert.Equal(TableH - 45, outline.Max(p => p.Y), 6);
    }

    [Fact]
    public void A_picture_off_the_table_is_refused()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Convert(
            LbrnXml.ImageLayer(0, dpi: 500), LbrnXml.Bitmap(0, PngWriter.Solid(4, 4, 0), 20, 20, "1 0 0 1 5 50")));

        Assert.Contains("off the", error.Message);
    }
}
