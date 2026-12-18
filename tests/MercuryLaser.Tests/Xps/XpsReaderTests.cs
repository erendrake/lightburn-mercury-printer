using System.IO.Compression;
using MercuryLaser.Geometry;
using MercuryLaser.Tests.Support;
using MercuryLaser.Xps;

namespace MercuryLaser.Tests.Xps;

public class XpsReaderTests
{
    private const string Square = "M 0,0 L 96,0 96,96 0,96 Z";

    private static XpsPage Read(params string[] elements)
    {
        using ZipArchive zip = XpsFile.WithPages(XpsFile.Page(elements));
        return XpsReader.Read(zip);
    }

    [Fact]
    public void Reads_the_page_size()
    {
        XpsPage page = Read();

        Assert.Equal(816, page.Width);
        Assert.Equal(1056, page.Height);
        Assert.Empty(page.Shapes);
    }

    [Fact]
    public void A_filled_path_has_a_fill_color_and_no_stroke()
    {
        XpsShape shape = Assert.Single(Read($"<Path Data=\"{Square}\" Fill=\"#FF000000\"/>").Shapes);

        Assert.Equal(new Rgb(0, 0, 0), shape.Fill);
        Assert.Null(shape.Stroke);
        Assert.True(Assert.Single(shape.Subpaths).Closed);
    }

    [Fact]
    public void An_outlined_path_has_a_stroke_color_and_no_fill()
    {
        XpsShape shape = Assert.Single(Read($"<Path Data=\"{Square}\" Stroke=\"#FFFF0000\" StrokeThickness=\"0.5\"/>").Shapes);

        Assert.Null(shape.Fill);
        Assert.Equal(new Rgb(255, 0, 0), shape.Stroke);
    }

    [Fact]
    public void A_path_with_neither_fill_nor_stroke_is_left_out()
    {
        Assert.Empty(Read($"<Path Data=\"{Square}\"/>", $"<Path Data=\"{Square}\" Fill=\"#00FFFFFF\"/>").Shapes);
    }

    [Fact]
    public void A_fully_transparent_path_is_left_out()
    {
        Assert.Empty(Read($"<Path Data=\"{Square}\" Fill=\"#FF000000\" Opacity=\"0\"/>").Shapes);
    }

    [Fact]
    public void A_paths_own_transform_is_applied()
    {
        XpsPage page = Read($"<Path Data=\"M 0,0 L 10,0\" Stroke=\"#FF000000\" RenderTransform=\"2,0,0,2,100,50\"/>");

        Assert.Equal(new List<Point2> { new(100, 50), new(120, 50) }, page.Shapes[0].Subpaths[0].Points);
    }

    [Fact]
    public void Canvas_transforms_nest()
    {
        XpsPage page = Read(
            "<Canvas RenderTransform=\"1,0,0,1,100,0\"><Canvas RenderTransform=\"2,0,0,2,0,0\">" +
            "<Path Data=\"M 1,1 L 2,1\" Stroke=\"#FF000000\"/></Canvas></Canvas>");

        // Doubled by the inner canvas, then moved by the outer one.
        Assert.Equal(new List<Point2> { new(102, 2), new(104, 2) }, page.Shapes[0].Subpaths[0].Points);
    }

    [Fact]
    public void A_transform_can_be_written_as_a_child_element()
    {
        XpsPage page = Read(
            "<Canvas><Canvas.RenderTransform><MatrixTransform Matrix=\"1,0,0,1,7,9\"/></Canvas.RenderTransform>" +
            "<Path Data=\"M 0,0 L 1,0\" Stroke=\"#FF000000\"/></Canvas>");

        Assert.Equal(new Point2(7, 9), page.Shapes[0].Subpaths[0].Points[0]);
    }

    [Fact]
    public void A_fill_can_be_written_as_a_child_brush()
    {
        XpsPage page = Read($"<Path Data=\"{Square}\"><Path.Fill><SolidColorBrush Color=\"#FF00E000\"/></Path.Fill></Path>");

        Assert.Equal(new Rgb(0, 0xE0, 0), page.Shapes[0].Fill);
    }

    [Fact]
    public void Brushes_and_geometries_can_come_from_the_pages_resources()
    {
        XpsPage page = Read(
            "<FixedPage.Resources><ResourceDictionary>" +
            "<SolidColorBrush x:Key=\"b0\" Color=\"#FF0000FF\"/>" +
            "<PathGeometry x:Key=\"g0\" Figures=\"M 0,0 L 5,0 5,5 Z\" FillRule=\"NonZero\"/>" +
            "</ResourceDictionary></FixedPage.Resources>",
            "<Path Data=\"{StaticResource g0}\" Fill=\"{StaticResource b0}\"/>");
        XpsShape shape = Assert.Single(page.Shapes);

        Assert.Equal(new Rgb(0, 0, 255), shape.Fill);
        Assert.False(shape.EvenOdd);
        Assert.Equal(3, shape.Subpaths[0].Points.Count);
    }

    [Fact]
    public void Resources_can_live_in_a_separate_part_of_the_file()
    {
        string page = XpsFile.Page(
            "<FixedPage.Resources><ResourceDictionary Source=\"/Resources/dict.dict\"/></FixedPage.Resources>",
            $"<Path Data=\"{Square}\" Fill=\"{{StaticResource ink}}\"/>");
        string dictionary =
            "<ResourceDictionary xmlns=\"http://schemas.microsoft.com/xps/2005/06\" " +
            "xmlns:x=\"http://schemas.microsoft.com/xps/2005/06/resourcedictionary-key\">" +
            "<SolidColorBrush x:Key=\"ink\" Color=\"#FF102030\"/></ResourceDictionary>";
        using ZipArchive zip = XpsFile.WithParts(("Documents/1/Pages/1.fpage", page), ("Resources/dict.dict", dictionary));

        Assert.Equal(new Rgb(0x10, 0x20, 0x30), XpsReader.Read(zip).Shapes[0].Fill);
    }

    [Fact]
    public void A_missing_resource_is_reported()
    {
        Assert.Throws<InvalidDataException>(() => Read($"<Path Data=\"{Square}\" Fill=\"{{StaticResource nope}}\"/>"));
    }

    [Fact]
    public void An_inline_geometry_brings_its_own_fill_rule_and_transform()
    {
        XpsPage page = Read(
            "<Path Fill=\"#FF000000\"><Path.Data>" +
            "<PathGeometry Figures=\"M 0,0 L 5,0 5,5 Z\" FillRule=\"NonZero\" Transform=\"1,0,0,1,10,10\"/>" +
            "</Path.Data></Path>");
        XpsShape shape = Assert.Single(page.Shapes);

        Assert.False(shape.EvenOdd);
        Assert.Equal(new Point2(10, 10), shape.Subpaths[0].Points[0]);
    }

    [Fact]
    public void Text_is_counted_and_reported_not_drawn()
    {
        XpsPage page = Read("<Glyphs UnicodeString=\"Hi\"/>", "<Glyphs UnicodeString=\"there\"/>");

        Assert.Empty(page.Shapes);
        Assert.Contains("2 piece(s) of text were skipped", Assert.Single(page.Warnings));
    }

    [Fact]
    public void A_gradient_fill_is_reported_not_guessed()
    {
        XpsPage page = Read($"<Path Data=\"{Square}\"><Path.Fill><LinearGradientBrush/></Path.Fill></Path>");

        Assert.Empty(page.Shapes);
        Assert.Contains("picture or gradient fill", Assert.Single(page.Warnings));
    }

    [Fact]
    public void Anything_else_on_the_page_is_reported_by_name()
    {
        Assert.Contains("unsupported item (Hologram)", Assert.Single(Read("<Hologram/>").Warnings));
    }

    [Fact]
    public void Only_the_first_page_is_used_and_the_rest_are_reported()
    {
        using ZipArchive zip = XpsFile.WithPages(
            XpsFile.Page($"<Path Data=\"{Square}\" Fill=\"#FF000000\"/>"),
            XpsFile.Page($"<Path Data=\"{Square}\" Fill=\"#FFFF0000\"/>"));
        XpsPage page = XpsReader.Read(zip);

        Assert.Equal(new Rgb(0, 0, 0), Assert.Single(page.Shapes).Fill);
        Assert.Contains("2 pages", Assert.Single(page.Warnings));
    }

    [Fact]
    public void A_zip_with_no_page_is_not_an_xps_file()
    {
        using ZipArchive zip = XpsFile.WithParts(("readme.txt", "hello"));

        Assert.Throws<InvalidDataException>(() => XpsReader.Read(zip));
    }

    [Fact]
    public void Reads_from_a_file_on_disk()
    {
        string path = XpsFile.SaveTemp(XpsFile.Page($"<Path Data=\"{Square}\" Fill=\"#FF000000\"/>"));
        try
        {
            Assert.Single(XpsReader.Read(path).Shapes);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_damaged_printout_says_so_in_plain_words()
    {
        string path = XpsFile.SaveTemp("<FixedPage Width=");
        try
        {
            InvalidDataException error = Assert.Throws<InvalidDataException>(() => XpsReader.Read(path));
            Assert.Equal("This printout is damaged. Print the drawing to a file again.", error.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
