using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.LightBurn;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

/// <summary>The job resolution comes from LightBurn's Fill layers (D50). Checked on the job the laser would get.</summary>
public class LightBurnResolutionTests
{
    private static LaserJob Convert(params string[] elements) =>
        LightBurnConverter.Convert(new LaserSettings { Dpi = 500, LightBurnOrigin = "bottomLeft" }, LbrnReader.Parse(LbrnXml.Project(elements)), "Test");

    private static int JobDpi(LaserJob job)
    {
        string commands = JobDecoder.Decode(job.Bytes).CommandText;
        int start = commands.IndexOf("SC0,", StringComparison.Ordinal) + 4;
        return int.Parse(commands[start..commands.IndexOf(',', start)]);
    }

    private static string FillLayer(int index, double? interval = null, string extra = "") =>
        LbrnXml.Layer(index, type: "Scan", priority: index, interval: interval, extra: extra);

    // ---- reading the file ----

    [Fact]
    public void Reader_takes_the_line_interval_and_defaults_it_to_LightBurns_0_1_mm()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(FillLayer(0, interval: 0.0508), FillLayer(1)));

        Assert.Equal(0.0508, project.Layers[0].IntervalMm, 6);
        Assert.Equal(0.1, project.Layers[1].IntervalMm, 6);
    }

    [Fact]
    public void Reader_takes_the_PPI_and_frequency_switches()
    {
        LbrnProject project = LbrnReader.Parse(LbrnXml.Project(
            FillLayer(0, extra: """<PPI Value="300"/><enablePPI Value="1"/><frequency Value="5000"/><overrideFrequency Value="1"/>"""),
            FillLayer(1, extra: """<PPI Value="0"/><enablePPI Value="0"/><frequency Value="20000"/><overrideFrequency Value="0"/>""")));

        Assert.True(project.Layers[0].PpiEnabled);
        Assert.Equal(300, project.Layers[0].Ppi);
        Assert.True(project.Layers[0].FrequencyOverridden);
        Assert.Equal(5000, project.Layers[0].FrequencyHz);
        Assert.False(project.Layers[1].PpiEnabled);
        Assert.False(project.Layers[1].FrequencyOverridden);
    }

    // ---- choosing the resolution ----

    [Theory]
    [InlineData(0.0254, 1000)]
    [InlineData(0.0423, 600)]
    [InlineData(0.0508, 500)]
    [InlineData(0.0847, 300)]
    [InlineData(0.1016, 250)]
    [InlineData(0.127, 200)]
    public void A_fill_layer_set_to_one_of_the_lasers_resolutions_is_engraved_at_it_without_a_warning(double interval, int dpi)
    {
        LaserJob job = Convert(FillLayer(0, interval), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(dpi, JobDpi(job));
        Assert.Empty(job.Warnings);
        Assert.Contains($"Resolution {dpi} DPI, from layer C00's line interval", job.Report);
    }

    [Fact]
    public void LightBurns_default_interval_is_254_DPI_and_runs_at_250_with_only_a_report_line()
    {
        LaserJob job = Convert(FillLayer(0), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(250, JobDpi(job));
        Assert.Empty(job.Warnings);
        Assert.Contains("0.1 mm = 254 DPI, the nearest the laser has", job.Report);
    }

    [Theory]
    [InlineData(0.07, 363, 300)]
    [InlineData(0.035, 726, 600)]
    [InlineData(0.02, 1270, 1000)]
    [InlineData(0.2, 127, 200)]
    public void A_resolution_the_laser_does_not_have_is_flagged_and_the_nearest_one_is_used(double interval, int asked, int used)
    {
        LaserJob job = Convert(FillLayer(0, interval), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(used, JobDpi(job));
        string warning = Assert.Single(job.Warnings);
        Assert.Contains($"Layer C00 is set to {asked} DPI", warning);
        Assert.Contains("1000, 600, 500, 300, 250 or 200 DPI", warning);
        Assert.Contains($"Used {used} DPI", warning);
    }

    [Fact]
    public void Fill_layers_that_disagree_run_at_the_finest_and_say_which_layers_get_finer_lines()
    {
        LaserJob job = Convert(
            FillLayer(0, interval: 0.127), LbrnXml.Square(0, 100, 100, 10),
            FillLayer(1, interval: 0.0508), LbrnXml.Square(1, 200, 100, 10));

        Assert.Equal(500, JobDpi(job));
        string warning = Assert.Single(job.Warnings);
        Assert.Contains("Layer(s) C00 (200 DPI) will be engraved at 500 DPI", warning);
    }

    [Fact]
    public void A_cut_only_file_uses_the_settings_resolution()
    {
        LaserJob job = Convert(LbrnXml.Layer(0, type: "Cut", interval: 0.127), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(500, JobDpi(job));
        Assert.Empty(job.Warnings);
        Assert.Contains("Resolution 500 DPI from the settings (nothing to engrave).", job.Report);
    }

    [Fact]
    public void Fill_layers_that_are_not_sent_do_not_choose_the_resolution()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, type: "Scan", interval: 0.127, output: false), LbrnXml.Square(0, 100, 100, 10),
            LbrnXml.Layer(1, type: "Cut", priority: 1), LbrnXml.Square(1, 200, 100, 10),
            LbrnXml.Layer(2, type: "Scan", interval: 0.0254, priority: 2));     // no shapes

        Assert.Equal(500, JobDpi(job));
    }

    [Fact]
    public void An_offset_fill_layer_chooses_the_resolution_like_a_fill()
    {
        LaserJob job = Convert(LbrnXml.Layer(0, type: "Offset", interval: 0.0254), LbrnXml.Square(0, 100, 100, 10));

        Assert.Equal(1000, JobDpi(job));
    }

    [Fact]
    public void The_drawing_lands_in_the_same_place_whatever_the_resolution()
    {
        LaserJob coarse = Convert(FillLayer(0, interval: 0.127), LbrnXml.Square(0, 100, 100, 20));
        LaserJob fine = Convert(FillLayer(0, interval: 0.0254), LbrnXml.Square(0, 100, 100, 20));

        Assert.Equal(coarse.Placement.Replace("200 DPI", ""), fine.Placement.Replace("1000 DPI", ""));
        int coarseRows = JobDecoder.Decode(coarse.Bytes).Rows.Count;
        Assert.InRange(JobDecoder.Decode(fine.Bytes).Rows.Count, 5 * coarseRows - 5, 5 * coarseRows + 5);
    }

    // ---- PPI and frequency ----

    [Fact]
    public void PPI_turned_on_is_flagged_because_the_job_always_runs_on_PPI_Auto()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, type: "Cut", extra: """<PPI Value="300"/><enablePPI Value="1"/>"""), LbrnXml.Square(0, 100, 100, 10));

        string warning = Assert.Single(job.Warnings);
        Assert.Contains("Layer C00 has PPI turned on (300)", warning);
        Assert.Contains("PIAuto", JobDecoder.Decode(job.Bytes).CommandText);
    }

    [Fact]
    public void A_frequency_override_is_flagged()
    {
        LaserJob job = Convert(
            FillLayer(0, interval: 0.0508, extra: """<frequency Value="5000"/><overrideFrequency Value="1"/>"""),
            LbrnXml.Square(0, 100, 100, 10));

        string warning = Assert.Single(job.Warnings);
        Assert.Contains("Layer C00 has a laser frequency set (5000 Hz)", warning);
    }

    [Fact]
    public void PPI_and_frequency_values_left_switched_off_are_not_flagged()
    {
        LaserJob job = Convert(
            FillLayer(0, interval: 0.0508,
                extra: """<PPI Value="0"/><enablePPI Value="0"/><frequency Value="20000"/><overrideFrequency Value="0"/>"""),
            LbrnXml.Square(0, 100, 100, 10));

        Assert.Empty(job.Warnings);
    }

    [Fact]
    public void PPI_on_a_layer_that_is_not_sent_is_not_flagged()
    {
        LaserJob job = Convert(
            LbrnXml.Layer(0, type: "Cut", output: false, extra: """<enablePPI Value="1"/>"""), LbrnXml.Square(0, 100, 100, 10),
            LbrnXml.Layer(1, type: "Cut", priority: 1), LbrnXml.Square(1, 200, 100, 10));

        Assert.DoesNotContain(job.Warnings, w => w.Contains("PPI"));
    }
}
