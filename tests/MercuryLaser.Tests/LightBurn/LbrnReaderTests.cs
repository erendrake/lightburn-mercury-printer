using MercuryLaser.Geometry;
using MercuryLaser.Imaging;
using MercuryLaser.LightBurn;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

public class LbrnReaderTests
{
    private static LbrnLayer OnlyLayer(LbrnProject project) => Assert.Single(project.Layers);

    private static (double Left, double Bottom, double Right, double Top) Bounds(Subpath path) =>
        (path.Points.Min(p => p.X), path.Points.Min(p => p.Y), path.Points.Max(p => p.X), path.Points.Max(p => p.Y));

    // ---- the file as a whole ----

    [Fact]
    public void Reads_the_version_that_saved_the_file()
    {
        Assert.Equal("2.2.02", LbrnReader.Parse(LbrnXml.Project()).AppVersion);
    }

    [Fact]
    public void Reads_the_device_the_file_was_saved_for()
    {
        Assert.Equal("", LbrnReader.Parse(LbrnXml.Project()).DeviceName);
        Assert.Equal("Mercury", LbrnReader.Parse(LbrnXml.ProjectSavedFor("Mercury")).DeviceName);
        Assert.Equal("No Machine", LbrnReader.Parse(LbrnXml.ProjectSavedFor("No Machine")).DeviceName);
    }

    [Fact]
    public void Reads_the_page_names_in_order()
    {
        Assert.Empty(LbrnReader.Parse(LbrnXml.Project()).PageNames);                                   // before pages existed
        Assert.Equal("Page 1", string.Join(" | ", LbrnReader.Parse(LbrnXml.ProjectWithPages(["Page 1"])).PageNames));
        Assert.Equal("Front | Back | Cover",
                     string.Join(" | ", LbrnReader.Parse(LbrnXml.ProjectWithPages(["Front", "Back", "Cover"])).PageNames));
    }

    [Fact]
    public void An_ordinary_group_is_not_a_page()
    {
        string group = """<Shape Type="Group"><XForm>1 0 0 1 0 0</XForm><Children></Children></Shape>""";

        Assert.Equal("Page 1", string.Join(" | ", LbrnReader.Parse(LbrnXml.ProjectWithPages(["Page 1"], group)).PageNames));
    }

    /// <summary>Two pages, each with one square on layer 0: the first at (10, 10), the second at (50, 50).</summary>
    private static string TwoPages() =>
        LbrnXml.ProjectWithPages(["Page 1"], LbrnXml.Layer(0), LbrnXml.Square(0, 10, 10, 5),
                                 LbrnXml.PageGroup("Page 2", LbrnXml.Square(0, 50, 50, 5)));

    private static double LeftmostX(LbrnProject project) => project.Layers.Single().Paths.SelectMany(p => p.Points).Min(p => p.X);

    [Fact]
    public void Only_the_chosen_page_is_read()
    {
        LbrnProject first = LbrnReader.Parse(TwoPages(), page: 0);
        LbrnProject second = LbrnReader.Parse(TwoPages(), page: 1);

        Assert.Equal("Page 1 | Page 2", string.Join(" | ", second.PageNames));
        Assert.Equal(10, LeftmostX(first));
        Assert.Single(first.Layers.Single().Paths);
        Assert.Equal(50, LeftmostX(second));
        Assert.Single(second.Layers.Single().Paths);
        Assert.Equal(1, second.Page);
        Assert.True(second.PageShapesKnown);
    }

    [Fact]
    public void Without_a_choice_the_page_showing_at_the_save_is_read()
    {
        LbrnProject savedOnFirst = LbrnReader.Parse(TwoPages());
        LbrnProject savedOnSecond = LbrnReader.Parse(LbrnXml.SavedOnPage(TwoPages(), 1));

        Assert.Equal((0, 0), (savedOnFirst.Page, savedOnFirst.SavedPage));
        Assert.Equal((1, 1), (savedOnSecond.Page, savedOnSecond.SavedPage));
        Assert.Equal(50, LeftmostX(savedOnSecond));
    }

    [Fact]
    public void A_copy_on_a_later_page_uses_the_points_spelled_out_on_the_first()
    {
        // As in Chris's two-page file: page 2 holds copies that only name the lists page 1 spells out.
        string corners = LbrnXml.Corners((0, 0), (5, 0), (5, 5), (0, 5));
        string xml = LbrnXml.ProjectWithPages(["Page 1"], LbrnXml.Layer(0),
            LbrnXml.Path(0, corners, "LineClosed", vertId: 3, primId: 4),
            LbrnXml.PageGroup("Page 2", LbrnXml.Path(0, null, null, "1 0 0 1 80 80", vertId: 3, primId: 4)));

        LbrnProject second = LbrnReader.Parse(xml, page: 1);

        Assert.Equal(80, LeftmostX(second));
        Assert.Empty(second.Notes);
    }

    [Fact]
    public void Things_skipped_on_other_pages_are_not_reported()
    {
        string picture = """<Shape Type="Bitmap" CutIndex="0"><XForm>1 0 0 1 0 0</XForm></Shape>""";
        string xml = LbrnXml.ProjectWithPages(["Page 1"], LbrnXml.Layer(0), LbrnXml.Square(0, 10, 10, 5),
                                              LbrnXml.PageGroup("Page 2", picture, LbrnXml.Square(0, 50, 50, 5)));

        Assert.Empty(LbrnReader.Parse(xml, page: 0).Notes);
        Assert.Equal("Skipped 1 picture(s) saved without the picture itself.", string.Join("|", LbrnReader.Parse(xml, page: 1).Notes));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    public void A_page_the_file_does_not_have_is_refused_by_name(int page)
    {
        PageNotFoundException error = Assert.Throws<PageNotFoundException>(() => LbrnReader.Parse(TwoPages(), page));

        Assert.Equal($"This LightBurn file has 2 pages (Page 1, Page 2). There is no page {page + 1}.", error.Message);
    }

    [Fact]
    public void A_file_with_one_page_has_only_page_one()
    {
        Assert.Single(LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Square(0, 10, 10, 5)), page: 0).Layers.Single().Paths);
        PageNotFoundException error = Assert.Throws<PageNotFoundException>(() => LbrnReader.Parse(LbrnXml.Project(), page: 1));
        Assert.Equal("This LightBurn file has one page. There is no page 2.", error.Message);
    }

    [Fact]
    public void Pages_listed_only_on_the_root_element_count_too()
    {
        // Not how 2.2.02 saves them, but it was the first guess, and counting them costs nothing.
        string xml = LbrnXml.Project().Replace(" FormatVersion=\"1\"", " FormatVersion=\"1\" Page0Name=\"A\" Page1Name=\"B\"");

        Assert.Equal("A | B", string.Join(" | ", LbrnReader.Parse(xml).PageNames));
        Assert.False(LbrnReader.Parse(xml).PageShapesKnown);             // which shapes are on page B is not known
    }

    [Fact]
    public void A_current_page_past_the_pages_found_means_there_are_more_pages()
    {
        string xml = LbrnXml.Project().Replace(" FormatVersion=\"1\"", " FormatVersion=\"1\" CurrentPage=\"2\" Page0Name=\"Page 1\"");

        Assert.Equal("Page 1 | page 2 | page 3", string.Join(" | ", LbrnReader.Parse(xml).PageNames));
        Assert.False(LbrnReader.Parse(xml).PageShapesKnown);
    }

    [Fact]
    public void A_page_group_without_a_first_page_name_is_a_layout_not_seen()
    {
        string xml = LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Square(0, 10, 10, 5), LbrnXml.PageGroup("Other", LbrnXml.Square(0, 50, 50, 5)));

        LbrnProject project = LbrnReader.Parse(xml);

        Assert.False(project.PageShapesKnown);
        Assert.Equal(2, project.Layers.Single().Paths.Count);           // everything read together, so it will be refused
    }

    [Fact]
    public void Reads_the_mirror_flags()
    {
        Assert.False(LbrnReader.Parse(LbrnXml.Project()).MirrorY);
        Assert.True(LbrnReader.Parse(LbrnXml.Project(mirrorY: true)).MirrorY);
    }

    [Fact]
    public void Rejects_a_file_that_is_not_a_LightBurn_project()
    {
        Assert.Throws<InvalidDataException>(() => LbrnReader.Parse("<svg/>"));
    }

    [Fact]
    public void Rejects_the_old_lbrn_format_with_advice()
    {
        NotSupportedException error = Assert.Throws<NotSupportedException>(
            () => LbrnReader.Parse("""<LightBurnProject AppVersion="0.9.20" FormatVersion="0"/>"""));

        Assert.Contains("save it as .lbrn2", error.Message);
    }

    // ---- layers ----

    [Fact]
    public void Reads_a_layers_settings()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(3, type: "Scan", power: 35.5, speed: 12.5, passes: 2, priority: 4, output: false, name: "Text")));
        LbrnLayer layer = OnlyLayer(project);

        Assert.Equal(3, layer.Index);
        Assert.Equal("Text", layer.Name);
        Assert.Equal("Scan", layer.Mode);
        Assert.Equal(35.5, layer.Power);
        Assert.Equal(12.5, layer.Speed);
        Assert.Equal(2, layer.Passes);
        Assert.Equal(4, layer.Priority);
        Assert.False(layer.Output);
    }

    [Fact]
    public void A_layer_with_settings_missing_gets_safe_defaults()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project("""<CutSetting type="Cut"><index Value="5"/></CutSetting>"""));
        LbrnLayer layer = OnlyLayer(project);

        Assert.Equal(5, layer.Index);
        Assert.Equal(0, layer.Power);
        Assert.Equal(1, layer.Passes);
        Assert.True(layer.Output);
    }

    [Fact]
    public void Sub_layers_are_reported_and_only_the_main_settings_used()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            """<CutSetting type="Cut"><index Value="0"/><name Value="C00"/><maxPower Value="10"/><SubLayer type="Scan"><maxPower Value="90"/></SubLayer></CutSetting>"""));

        Assert.Equal(10, OnlyLayer(project).Power);
        Assert.Contains(project.Notes, note => note.Contains("C00 has sub-layers"));
    }

    // ---- shapes ----

    [Fact]
    public void A_rect_is_centred_on_its_position()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), LbrnXml.Rect(0, width: 40, height: 20, centerX: 100, centerY: 50)));
        Subpath outline = Assert.Single(OnlyLayer(project).Paths);

        Assert.True(outline.Closed);
        Assert.Equal((80.0, 40.0, 120.0, 60.0), Bounds(outline));
    }

    [Fact]
    public void An_ellipse_is_centred_on_its_position()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), LbrnXml.Ellipse(0, radiusX: 30, radiusY: 10, centerX: 100, centerY: 50)));
        Subpath outline = Assert.Single(OnlyLayer(project).Paths);

        Assert.True(outline.Closed);
        (double left, double bottom, double right, double top) = Bounds(outline);
        // A many-sided polygon, so within a thousandth of a millimetre rather than exact.
        Assert.Equal(70, left, 3);
        Assert.Equal(40, bottom, 3);
        Assert.Equal(130, right, 3);
        Assert.Equal(60, top, 3);
    }

    [Fact]
    public void A_LineClosed_path_becomes_a_closed_outline_through_its_points()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Square(0, left: 10, bottom: 20, size: 5)));
        Subpath outline = Assert.Single(OnlyLayer(project).Paths);

        Assert.True(outline.Closed);
        Assert.Equal(
            new List<Point2> { new(10, 20), new(15, 20), new(15, 25), new(10, 25), new(10, 20) },
            outline.Points);
    }

    [Fact]
    public void A_LineOpen_path_stays_open()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), LbrnXml.Path(0, LbrnXml.Corners((0, 0), (10, 0), (10, 10)), "LineOpen")));
        Subpath outline = Assert.Single(OnlyLayer(project).Paths);

        Assert.False(outline.Closed);
        Assert.Equal(3, outline.Points.Count);
    }

    [Fact]
    public void Segments_that_do_not_join_up_become_separate_outlines()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), LbrnXml.Path(0, LbrnXml.Corners((0, 0), (10, 0), (50, 50), (60, 50)), "L0 1L2 3")));
        List<Subpath> outlines = OnlyLayer(project).Paths;

        Assert.Equal(2, outlines.Count);
        Assert.Equal(new List<Point2> { new(0, 0), new(10, 0) }, outlines[0].Points);
        Assert.Equal(new List<Point2> { new(50, 50), new(60, 50) }, outlines[1].Points);
    }

    [Fact]
    public void A_curve_uses_the_leaving_handle_of_its_first_point_and_the_arriving_handle_of_its_second()
    {
        // From (0,0) leaving towards (0,10), to (10,10) arriving from (10,0): the middle is (5,5).
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), LbrnXml.Path(0, "V0 0c0x0c0y10c1x1V10 10c0x1c1x10c1y0", "B0 1")));
        Subpath outline = Assert.Single(OnlyLayer(project).Paths);

        Assert.Equal(new Point2(0, 0), outline.Points[0]);
        Assert.Equal(new Point2(10, 10), outline.Points[^1]);
        Assert.Contains(outline.Points, p => Math.Abs(p.X - 5) < 1e-9 && Math.Abs(p.Y - 5) < 1e-9);
        Assert.True(outline.Points.Count > 50);
    }

    [Fact]
    public void A_curve_with_a_handle_that_has_no_y_bends_the_way_LightBurn_draws_it()
    {
        // LightBurn 2.2.02 drew this curve through (14.125, 19.375), so "c1x1" is a handle at (1, 0).
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), LbrnXml.Path(0, "V40 20c0x10c0y30c1x1V40 45c0x55c0y60c1x1", "B0 1")));
        Subpath outline = Assert.Single(OnlyLayer(project).Paths);

        Assert.Contains(outline.Points, p => Math.Abs(p.X - 14.125) < 0.1 && Math.Abs(p.Y - 19.375) < 0.1);
    }

    [Fact]
    public void A_shapes_transform_places_it()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0),
            LbrnXml.Path(0, LbrnXml.Corners((0, 0), (10, 0)), "LineOpen", transform: "2 0 0 3 100 200")));

        Assert.Equal(new List<Point2> { new(100, 200), new(120, 200) }, Assert.Single(OnlyLayer(project).Paths).Points);
    }

    [Fact]
    public void Shapes_that_share_a_point_list_by_ID_get_the_same_outline()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0),
            LbrnXml.Path(0, LbrnXml.Corners((0, 0), (10, 0), (10, 10)), "LineClosed", vertId: 7, primId: 1),
            LbrnXml.Path(0, vertices: null, primitives: null, transform: "1 0 0 1 100 0", vertId: 7, primId: 1)));
        List<Subpath> outlines = OnlyLayer(project).Paths;

        Assert.Equal(2, outlines.Count);
        Assert.Equal(outlines[0].Points.Select(p => new Point2(p.X + 100, p.Y)).ToList(), outlines[1].Points);
    }

    [Fact]
    public void A_shared_LineClosed_is_expanded_for_each_shapes_own_point_count()
    {
        // The bug Chris's real file exposed: a triangle defines PrimID 1 as "LineClosed",
        // then a pentagon with its own points reuses PrimID 1.
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0),
            LbrnXml.Path(0, LbrnXml.Corners((0, 0), (10, 0), (5, 8)), "LineClosed", vertId: 1, primId: 1),
            LbrnXml.Path(0, LbrnXml.Corners((20, 0), (30, 0), (33, 8), (25, 14), (17, 8)), primitives: null, vertId: 2, primId: 1)));
        List<Subpath> outlines = OnlyLayer(project).Paths;

        Assert.Equal(4, outlines[0].Points.Count);          // 3 corners, back to the start
        Assert.Equal(6, outlines[1].Points.Count);          // 5 corners, back to the start
        Assert.True(outlines[1].Closed);
    }

    [Fact]
    public void A_groups_transform_applies_on_top_of_its_childrens()
    {
        // The child sits at (10, 0); the group doubles everything and then moves it by (100, 200).
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0),
            LbrnXml.Group("2 0 0 2 100 200", LbrnXml.Rect(0, width: 4, height: 4, centerX: 10, centerY: 0))));
        Subpath outline = Assert.Single(OnlyLayer(project).Paths);

        Assert.Equal((116.0, 196.0, 124.0, 204.0), Bounds(outline));
    }

    [Fact]
    public void Groups_can_be_nested()
    {
        string inner = LbrnXml.Group("1 0 0 1 10 0", LbrnXml.Rect(0, 2, 2, centerX: 0, centerY: 0));
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Group("1 0 0 1 0 100", inner)));

        Assert.Equal((9.0, 99.0, 11.0, 101.0), Bounds(Assert.Single(OnlyLayer(project).Paths)));
    }

    [Fact]
    public void Shapes_go_to_the_layer_their_CutIndex_names()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), LbrnXml.Layer(2),
            LbrnXml.Square(2, 0, 0, 5), LbrnXml.Square(0, 0, 0, 5), LbrnXml.Square(2, 10, 0, 5)));

        Assert.Single(project.Layers.Single(l => l.Index == 0).Paths);
        Assert.Equal(2, project.Layers.Single(l => l.Index == 2).Paths.Count);
    }

    // ---- text ----

    [Fact]
    public void Text_uses_the_outlines_saved_with_it_and_their_own_placement()
    {
        // The text object says it is at (500, 500). Its saved outlines say (100, 50). The outlines win.
        string text = $"""
            <Shape Type="Text" CutIndex="0" Font="Arial" Str="A" H="10">
              <XForm>1 0 0 1 500 500</XForm>
              <BackupPath Type="Path" CutIndex="0">
                <XForm>1 0 0 1 100 50</XForm>
                <VertList>{LbrnXml.Corners((0, 0), (4, 0), (2, 6))}</VertList>
                <PrimList>LineClosed</PrimList>
              </BackupPath>
            </Shape>
            """;
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0, type: "Scan"), text));
        Subpath outline = Assert.Single(OnlyLayer(project).Paths);

        Assert.Equal((100.0, 50.0, 104.0, 56.0), Bounds(outline));
        Assert.Empty(project.Notes);
    }

    [Fact]
    public void Text_saved_without_outlines_is_skipped_with_advice()
    {
        string text = """<Shape Type="Text" CutIndex="0" Font="Arial" Str="Hello" H="10"><XForm>1 0 0 1 0 0</XForm></Shape>""";
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0), text, text));

        Assert.Empty(OnlyLayer(project).Paths);
        string note = Assert.Single(project.Notes);
        Assert.Contains("Skipped 2 text object(s) saved without outlines", note);
        Assert.Contains("Convert to Path", note);
    }

    // ---- things we do not handle ----

    [Fact]
    public void A_picture_that_is_not_a_PNG_is_skipped_with_a_note()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), """<Shape Type="Bitmap" CutIndex="0" W="10" H="10" Data="AAAA"/>"""));

        Assert.Equal("Skipped 1 picture(s) that could not be read (The picture is not a PNG).", Assert.Single(project.Notes));
        Assert.Empty(project.Layers[0].Images);
    }

    [Fact]
    public void A_picture_saved_without_its_data_is_skipped_with_a_note()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.ImageLayer(0), """<Shape Type="Bitmap" CutIndex="0" W="10" H="10" File="C:/photo.png" Data=""/>"""));

        Assert.Equal("Skipped 1 picture(s) saved without the picture itself.", Assert.Single(project.Notes));
    }

    [Fact]
    public void An_Image_layer_is_read_from_its_own_element()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.ImageLayer(3, mode: "jarvis", power: 35, speed: 250, dpi: 500, passes: 2, name: "Photo",
                               extra: """<minPower Value="5"/>""")));

        LbrnLayer layer = Assert.Single(project.Layers);
        Assert.Equal("Image", layer.Mode);
        Assert.Equal(3, layer.Index);
        Assert.Equal("Photo", layer.Name);
        Assert.Equal("jarvis", layer.ImageMode);
        Assert.Equal(35, layer.Power);
        Assert.Equal(5, layer.MinPower);
        Assert.Equal(250, layer.Speed);
        Assert.Equal(2, layer.Passes);
        Assert.Equal(25.4 / 500, layer.IntervalMm, 9);
    }

    [Fact]
    public void An_Image_layer_without_a_dpi_has_LightBurns_default_resolution()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.ImageLayer(0)));

        Assert.Equal(LbrnLayer.DefaultIntervalMm, project.Layers[0].IntervalMm);
    }

    [Fact]
    public void A_Fill_layer_ignores_the_dpi_older_LightBurn_writes_on_every_layer()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0, type: "Scan", interval: 0.0508, extra: """<dpi Value="254"/>""")));

        Assert.Equal(0.0508, project.Layers[0].IntervalMm);
    }

    [Fact]
    public void A_picture_is_read_with_its_size_place_and_adjustments()
    {
        byte[] png = PngWriter.Gray([[0, 255], [128, 64], [10, 20]]);
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.ImageLayer(0),
            LbrnXml.Bitmap(0, png, 20, 30, "1 0 0 1 100 50",
                           """Gamma="1.5" Contrast="10" Brightness="-5" EnhanceAmount="0" EnhanceRadius="0" EnhanceDenoise="0" """)));

        LbrnImage image = Assert.Single(project.Layers[0].Images);
        Assert.Equal(2, image.Pixels.Width);
        Assert.Equal(3, image.Pixels.Height);
        Assert.Equal([0, 255, 128, 64, 10, 20], image.Pixels.Pixels);
        Assert.Equal(20, image.WidthMm);
        Assert.Equal(30, image.HeightMm);
        Assert.Equal(new ImageAdjustments(1.5, -5, 10, 0), image.Adjustments);
        Assert.Empty(project.Notes);
    }

    [Fact]
    public void A_picture_is_centred_on_its_transform_with_its_first_stored_row_at_the_low_Y_edge()
    {
        byte[] png = PngWriter.Solid(4, 2, 0);
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.ImageLayer(0), LbrnXml.Bitmap(0, png, 20, 10, "1 0 0 1 100 50")));

        Affine toWorkspace = project.Layers[0].Images[0].PixelsToWorkspace;

        Assert.Equal(new Point2(90, 45), toWorkspace.Apply(0, 0));         // first pixel's corner: left, low Y
        Assert.Equal(new Point2(110, 55), toWorkspace.Apply(4, 2));
    }

    [Fact]
    public void A_picture_in_a_group_takes_the_groups_transform()
    {
        byte[] png = PngWriter.Solid(2, 2, 0);
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.ImageLayer(0), LbrnXml.Group("1 0 0 1 30 40", LbrnXml.Bitmap(0, png, 10, 10, "1 0 0 1 5 5"))));

        Assert.Equal(new Point2(35, 45), project.Layers[0].Images[0].PixelsToWorkspace.Apply(1, 1));
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(6, 1)]      // not compared with LightBurn's drawing yet
    public void A_polygon_is_read_with_a_note_unless_it_has_been_checked(int sides, int notes)
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0),
            $"""<Shape Type="Polygon" CutIndex="0" Rx="17" Ry="10" N="{sides}"><XForm>1 0 0 1 50 60</XForm></Shape>"""));

        Subpath outline = Assert.Single(OnlyLayer(project).Paths);
        Assert.Equal(sides + 1, outline.Points.Count);
        Assert.True(outline.Closed);
        Assert.Equal(50, outline.Points[0].X, 9);
        Assert.Equal(50, outline.Points[0].Y, 9);
        Assert.Equal(notes, project.Notes.Count);
    }

    [Fact]
    public void Unknown_shape_types_are_skipped_with_a_note_naming_the_type()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0), """<Shape Type="Hologram" CutIndex="0"/>"""));

        Assert.Contains("unknown type \"Hologram\"", Assert.Single(project.Notes));
    }

    [Fact]
    public void A_shape_on_a_layer_the_file_does_not_define_is_skipped_with_a_note()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Square(9, 0, 0, 5)));

        Assert.Empty(OnlyLayer(project).Paths);
        Assert.Contains("layer 9, which has no settings", Assert.Single(project.Notes));
    }

    [Fact]
    public void A_path_that_refers_to_a_point_list_nobody_defined_is_skipped_with_a_note()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), LbrnXml.Path(0, vertices: null, primitives: "LineClosed", vertId: 42)));

        Assert.Contains("path(s) with no points", Assert.Single(project.Notes));
    }

    [Fact]
    public void A_path_with_points_but_no_segments_is_skipped_with_a_note()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            LbrnXml.Layer(0), LbrnXml.Path(0, LbrnXml.Corners((0, 0), (1, 1)), primitives: null)));

        Assert.Contains("path(s) with no segment list", Assert.Single(project.Notes));
    }

    // ---- damaged files ----

    [Theory]
    [InlineData("<LightBurnProject><Shape Type=")]                                   // cut off in the middle
    [InlineData("this is not a drawing")]
    [InlineData("""<LightBurnProject><CutSetting type="Cut"><index Value="0"/><speed Value="fast"/></CutSetting></LightBurnProject>""")]
    public void A_damaged_file_says_so_in_plain_words(string text)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => LbrnReader.Parse(text));

        Assert.Equal("This file is damaged, or it is not a LightBurn file. Open it in LightBurn and save it again.", error.Message);
        Assert.NotNull(error.InnerException);
    }
}
