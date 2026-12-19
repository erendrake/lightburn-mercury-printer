using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.LightBurn;
using MercuryLaser.Tests.Support;
using MercuryLaser.Workflow;

namespace MercuryLaser.Tests.LightBurn;

/// <summary>
/// Chris's test drawing saved from LightBurn 2.2.02: two outlined squares on layers C00 and
/// C02, and a filled square, a filled rectangle and the word TEST on layer C03.
/// </summary>
public class RealLightBurnFileTests
{
    private static readonly string FilePath = TestFiles.PathTo(TestFiles.LightBurnProject);

    [Fact]
    public void The_reader_finds_three_layers_and_eight_outlines()
    {
        LbrnProject project = LbrnReader.Read(FilePath);

        Assert.Equal("2.2.02", project.AppVersion);
        Assert.Empty(project.Notes);
        Assert.Equal(new List<string> { "C00", "C02", "C03" }, project.Layers.Select(l => l.Name).ToList());
        Assert.Equal(new List<string> { "Cut", "Cut", "Scan" }, project.Layers.Select(l => l.Mode).ToList());
        Assert.Equal(new List<int> { 1, 1, 6 }, project.Layers.Select(l => l.Paths.Count).ToList());
        Assert.All(project.Layers.SelectMany(l => l.Paths), path => Assert.True(path.Closed));
    }

    [Fact]
    public void Every_layer_is_power_20_speed_100()
    {
        Assert.All(LbrnReader.Read(FilePath).Layers, layer =>
        {
            Assert.Equal(20, layer.Power);
            Assert.Equal(100, layer.Speed);
            Assert.Equal(1, layer.Passes);
        });
    }

    [Fact]
    public void The_letter_S_is_the_only_outline_with_curves()
    {
        // Rectangles and the letters T and E are a handful of corners. S is flattened curves.
        List<int> pointCounts = LbrnReader.Read(FilePath).Layers[2].Paths.Select(p => p.Points.Count).Order().ToList();

        Assert.True(pointCounts[^1] > 100);
        Assert.All(pointCounts.Take(5), count => Assert.InRange(count, 5, 13));
    }

    [Fact]
    public void Converting_it_gives_the_job_that_was_checked_by_eye()
    {
        LaserJob job = DrawingConverter.ConvertFile(AsSaved(), FilePath);
        DecodedJob decoded = JobDecoder.Decode(job.Bytes);

        // These numbers are from the conversion whose decoded picture was compared with the
        // drawing on 2026-12-16. If they change, look at the picture again (tools/render_job.py).
        // History: 44220 bytes at 500 DPI and speed 100% (2026-12-03); 43466 when the layers' 100 mm/s
        // became speed 9.4% (2026-12-08, a slower pen gets less run-up on each row); 43450 after the
        // table was measured at 597 x 410 mm the same day, which moved the drawing 48 mm toward the
        // back. The Fill layer has LightBurn's default line interval, 0.1 mm, so since D50 the job is 250 DPI.
        Assert.Equal(21304, job.Bytes.Length);                  // includes the 19-character job name
        Assert.Equal(new List<int> { 3, 1, 2 }, decoded.PenSelections);
        Assert.Equal(500, decoded.Rows.Count);
        Assert.Equal(8, decoded.Cuts.Count);
        Assert.Equal((1305, 2926, 2134, 3676), decoded.EngravedBounds(3));
        Assert.Equal("Big_Laser_Test_File", decoded.Name);
    }

    /// <summary>
    /// The file was saved before a device was set up in LightBurn, which behaves as a
    /// front-left origin. That is how it was drawn and how the picture was checked. The
    /// file says so itself (no mirror flags), so the default settings read it that way.
    /// </summary>
    private static LaserSettings AsSaved() => new();

    [Fact]
    public void It_is_read_from_the_front_left_corner_because_that_is_how_it_was_saved()
    {
        LaserJob job = DrawingConverter.ConvertFile(new LaserSettings(), FilePath);

        Assert.Equal(LightBurnOrigin.BottomLeft, LightBurnConverter.OriginOf(LbrnReader.Read(FilePath)));
        Assert.StartsWith("LightBurn's 0, 0 is the front left corner of the table.", job.Origin);
        Assert.Contains("origin front left (as saved in the file)", job.Report);
        Assert.DoesNotContain("origin at", job.Report);
    }

    [Theory]
    [InlineData(TestFiles.TwoPageLightBurnProject)]
    [InlineData(TestFiles.ThreePageLightBurnProject)]
    public void The_files_saved_from_a_back_left_device_say_so(string file)
    {
        // Chris saved these on 2026-12-04 with the device origin at back left.
        Assert.Equal(LightBurnOrigin.TopLeft, LightBurnConverter.OriginOf(LbrnReader.Read(TestFiles.PathTo(file))));
    }

    [Fact]
    public void It_has_one_page()
    {
        Assert.Equal("Page 1", string.Join(" | ", LbrnReader.Read(FilePath).PageNames));
    }

    [Fact]
    public void It_was_saved_before_a_machine_was_set_up_in_LightBurn_and_says_so()
    {
        Assert.Equal("No Machine", LbrnReader.Read(FilePath).DeviceName);

        LaserJob job = DrawingConverter.ConvertFile(new LaserSettings(), FilePath);
        Assert.Contains(job.Notes, note => note.StartsWith("This file was saved with no machine chosen in LightBurn."));
    }

    [Fact]
    public void The_report_matches_what_LaserSend_shows()
    {
        string report = DrawingConverter.ConvertFile(AsSaved(), FilePath).Report;

        Assert.Contains("  1  C00         Line        20     100      9.4       1  cut 1 path(s)", report);
        Assert.Contains("  2  C02         Line        20     100      9.4       1  cut 1 path(s)", report);
        Assert.Contains("  3  C03         Fill        20     100      9.4       1  engrave 84.5 x 76.6 mm", report);
        Assert.Contains("Drawing: 84.3 x 127.2 mm, top-left corner at 107.8, 246.4 mm from the laser's home corner. 250 DPI.", report);
    }
}
