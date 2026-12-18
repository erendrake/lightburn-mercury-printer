using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;
using MercuryLaser.Tests.Support;
using MercuryLaser.Xps;
using MercuryLaser.Workflow;

namespace MercuryLaser.Tests.Conversion;

/// <summary>The pieces of a job's description that the window lays out itself.</summary>
public class LaserJobDetailsTests
{
    // A 1 x 1 pixel PNG, as LightBurn would embed it.
    private const string TinyPng =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

    private static LaserJob Convert(params string[] elements) =>
        LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(LbrnXml.Project(elements)), "Test");

    [Fact]
    public void Pens_hold_the_same_rows_as_the_text_report()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, type: "Cut", power: 100, speed: 1067), LbrnXml.Layer(3, type: "Scan", power: 40, speed: 100, passes: 2, priority: 1),
            LbrnXml.Square(0, 100, 100, 20), LbrnXml.Square(3, 200, 100, 20));

        Assert.Equal(2, job.Pens.Count);
        Assert.Equal(new PenSummary(1, "C00", "Line", 100, 100, 1, "cut 1 path(s)", new Rgb(0, 0, 0), 1067), job.Pens[0]);
        Assert.Equal(2, job.Pens[1].Number);
        Assert.Equal("Fill", job.Pens[1].Kind);
        Assert.Equal(2, job.Pens[1].Passes);
        Assert.StartsWith("engrave 20", job.Pens[1].Work);
        foreach (PenSummary pen in job.Pens)
        {
            Assert.Contains($"{pen.Number,3}  {pen.Name,-10}  {pen.Kind,-7}", job.Report);
        }
    }

    [Fact]
    public void Each_pen_carries_its_LightBurn_layers_color()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(2), LbrnXml.Layer(3, priority: 1),
            LbrnXml.Square(2, 100, 100, 20), LbrnXml.Square(3, 200, 100, 20));

        Assert.Equal(new Rgb(0xFF, 0x00, 0x00), job.Pens[0].Color);
        Assert.Equal(new Rgb(0x00, 0xE0, 0x00), job.Pens[1].Color);
    }

    [Fact]
    public void Placement_and_notes_are_available_separately_and_match_the_report()
    {
        LaserJob job = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(
            LbrnXml.Project(mirrorY: true, LbrnXml.Layer(0, speed: 2000), LbrnXml.Square(0, 100, 100, 20))), "Test");

        // A file saved for back left: LightBurn's 100, 100 is 100, 100 from the laser's home corner.
        Assert.Equal("Drawing: 20 x 20 mm, top-left corner at 100, 100 mm from the laser's home corner. 500 DPI.", job.Placement);
        Assert.Contains("Layer C00 speed 2000 mm/s is faster than the laser's top speed, 1067 mm/s. Used the top speed.", job.Notes);
        Assert.Contains(job.Placement, job.Report);
        Assert.All(job.Notes, note => Assert.Contains("Note: " + note, job.Report));
    }

    [Fact]
    public void A_pen_with_nothing_to_do_says_so()
    {
        PenWork idle = new() { Name = "idle", Power = 10, Speed = 10 };
        PenWork busy = new() { Name = "busy", Power = 10, Speed = 10 };
        busy.Cuts.Add([new(100, 100), new(200, 100)]);

        LaserJob job = JobBuilder.Build(new LaserSettings(), "Job", [idle, busy], notes: [], allowMove: false);

        Assert.False(job.Pens[0].IsUsed);
        Assert.Equal(PenSummary.NotUsed, job.Pens[0].Work);
        Assert.Null(job.Pens[0].Color);
        Assert.True(job.Pens[1].IsUsed);
    }

    [Fact]
    public void A_printouts_pens_carry_the_colors_from_the_settings_file()
    {
        Subpath outline = new() { Closed = true };
        outline.Points.AddRange([new(96, 96), new(192, 96), new(192, 192)]);
        XpsPage page = new();
        page.Shapes.Add(new XpsShape { Subpaths = [outline], Stroke = new Rgb(255, 0, 0) });

        LaserJob job = XpsConverter.Convert(new LaserSettings(), page);

        Assert.Equal(new Rgb(255, 0, 0), Assert.Single(job.Pens, pen => pen.Name == "cut").Color);
        Assert.Null(job.Thumbnail);
    }

    // ---- the picture LightBurn saves in the file ----

    [Fact]
    public void The_thumbnail_is_decoded_from_the_file_and_passed_on_with_the_job()
    {
        LaserJob job = Convert($"<Thumbnail Source=\"{TinyPng}\"/>", LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 20));

        Assert.NotNull(job.Thumbnail);
        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, job.Thumbnail![..4]);
    }

    [Fact]
    public void A_file_without_a_thumbnail_has_none()
    {
        Assert.Null(LbrnReader.Parse(LbrnXml.Project(LbrnXml.Layer(0))).Thumbnail);
        Assert.Null(LbrnReader.Parse(LbrnXml.Project("<Thumbnail Source=\"\"/>")).Thumbnail);
    }

    [Fact]
    public void A_damaged_thumbnail_is_ignored_and_the_drawing_still_converts()
    {
        LaserJob job = Convert("<Thumbnail Source=\"this is not base64!\"/>", LbrnXml.Layer(0), LbrnXml.Square(0, 100, 100, 20));

        Assert.Null(job.Thumbnail);
        Assert.Single(job.Pens);
    }

    [Fact]
    public void The_real_LightBurn_file_carries_a_png_thumbnail()
    {
        LaserJob job = DrawingConverter.ConvertFile(new LaserSettings(), TestFiles.PathTo(TestFiles.LightBurnProject));

        Assert.NotNull(job.Thumbnail);
        Assert.Equal(3839, job.Thumbnail!.Length);
        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A }, job.Thumbnail[..8]);
        Assert.Equal(
            new List<Rgb?> { new Rgb(0, 0, 0), new Rgb(255, 0, 0), new Rgb(0, 0xE0, 0) },
            job.Pens.Select(pen => pen.Color).ToList());
    }
}
