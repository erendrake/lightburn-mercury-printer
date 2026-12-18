using System.Text.Json;
using MercuryLaser.Configuration;
using MercuryLaser.Machine;

namespace MercuryLaser.Tests.Configuration;

public class LaserSettingsTests
{
    [Fact]
    public void Defaults_describe_dads_setup()
    {
        LaserSettings settings = new();

        Assert.Equal("192.168.1.43", settings.Host);
        Assert.Equal(SendMethod.Lpr, settings.SendMethod);
        Assert.Equal(515, settings.LprPort);
        Assert.Equal(9100, settings.RawPort);
        Assert.Equal(500, settings.Dpi);
        Assert.Equal(597, settings.WorkspaceWidthMm);           // about 23.5 x 16 inches, measured on the laser
        Assert.Equal(410, settings.WorkspaceHeightMm);
        Assert.Null(settings.MoveTopLeftToXmm);
    }

    [Fact]
    public void The_default_queue_name_is_a_placeholder_that_must_be_replaced()
    {
        Assert.Contains("XXXXXX", new LaserSettings().LprQueue);
    }

    [Fact]
    public void Default_pens_follow_the_color_convention()
    {
        List<PenSpec> pens = PenSpec.Defaults();

        PenSpec red = Assert.Single(pens, p => p.Color == "#FF0000");
        Assert.True(red.Cut);
        Assert.False(red.Engrave);
        PenSpec black = Assert.Single(pens, p => p.Color == "#000000");
        Assert.True(black.Engrave);
        Assert.False(black.Cut);
    }

    [Fact]
    public void A_settings_file_from_before_the_origin_was_read_from_the_drawing_still_loads()
    {
        // lightBurnOrigin used to be a setting. It is ignored now: the corner comes from each file (D51).
        LaserSettings settings = LaserSettings.Parse("""{ "host": "10.0.0.9", "lightBurnOrigin": "topLeft" }""");

        Assert.Equal("10.0.0.9", settings.Host);
    }

    [Fact]
    public void Parse_accepts_comments_trailing_commas_and_any_letter_case()
    {
        LaserSettings settings = LaserSettings.Parse("""
            {
              // where the laser is
              "HOST": "10.0.0.9",
              "lprqueue": "PS-123456-P1",
              "dpi": 250,
            }
            """);

        Assert.Equal("10.0.0.9", settings.Host);
        Assert.Equal("PS-123456-P1", settings.LprQueue);
        Assert.Equal(250, settings.Dpi);
    }

    [Fact]
    public void Parse_keeps_defaults_for_anything_the_file_leaves_out()
    {
        LaserSettings settings = LaserSettings.Parse("""{ "dpi": 300 }""");

        Assert.Equal("192.168.1.43", settings.Host);
        Assert.Equal(4, settings.Pens.Count);
        Assert.True(settings.Cutout.Enabled);
    }

    [Fact]
    public void Parse_reads_the_nested_sections()
    {
        LaserSettings settings = LaserSettings.Parse("""
            {
              "fill": { "powers": [1, 2, 3], "speeds": [4, 5] },
              "cutout": { "enabled": false, "power": 80, "speed": 1.5 },
              "pens": [ { "name": "only", "color": "#112233", "power": 7, "speed": 8, "cut": true } ],
              "moveTopLeftToXmm": 30, "moveTopLeftToYmm": 20
            }
            """);

        Assert.Equal(new double[] { 1, 2, 3 }, settings.Fill.Powers);
        Assert.Equal(new double[] { 4, 5 }, settings.Fill.Speeds);
        Assert.False(settings.Cutout.Enabled);
        Assert.Equal(1.5, settings.Cutout.Speed);
        PenSpec pen = Assert.Single(settings.Pens);
        Assert.Equal("only", pen.Name);
        Assert.True(pen.Cut);
        Assert.False(pen.Engrave);
        Assert.Equal(30, settings.MoveTopLeftToXmm);
    }

    [Fact]
    public void Parse_reports_broken_json()
    {
        Assert.Throws<JsonException>(() => LaserSettings.Parse("{ \"dpi\": }"));
    }

    [Fact]
    public void Parse_rejects_a_file_that_holds_nothing()
    {
        Assert.Throws<InvalidOperationException>(() => LaserSettings.Parse("null"));
    }

    [Fact]
    public void Load_reads_the_file_it_is_given()
    {
        string path = Path.Combine(Path.GetTempPath(), $"settings-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{ "host": "laser.local" }""");
        try
        {
            Assert.Equal("laser.local", LaserSettings.Load(path).Host);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void The_settings_file_in_the_repo_loads_and_matches_the_built_in_defaults()
    {
        // pattern.json is copied beside the tests by the build, so Load(null) finds it.
        LaserSettings fromFile = LaserSettings.Load(null);
        LaserSettings builtIn = new();

        Assert.Equal(builtIn.Host, fromFile.Host);
        Assert.Equal(builtIn.Dpi, fromFile.Dpi);
        Assert.Equal(builtIn.Fill.Powers, fromFile.Fill.Powers);
        Assert.Equal(builtIn.Outline.Speeds, fromFile.Outline.Speeds);
        Assert.Equal(builtIn.WorkspaceHeightMm, fromFile.WorkspaceHeightMm);
        Assert.Equal(
            builtIn.Pens.Select(p => (p.Name, p.Color, p.Power, p.Speed, p.Cut, p.Engrave)).ToList(),
            fromFile.Pens.Select(p => (p.Name, p.Color, p.Power, p.Speed, p.Cut, p.Engrave)).ToList());     // in order: it is the order of work
    }

    [Fact]
    public void Engrave_order_is_back_to_front_unless_the_file_says_otherwise()
    {
        Assert.Equal(EngraveOrder.BackToFront, new LaserSettings().EngraveOrder);
        Assert.Equal(EngraveOrder.FrontToBack, LaserSettings.Parse("""{ "engraveOrder": "frontToBack" }""").EngraveOrder);
    }

    [Theory]
    [InlineData("\"raw\"", SendMethod.Raw)]
    [InlineData("\"RAW\"", SendMethod.Raw)]
    [InlineData("\"lpr\"", SendMethod.Lpr)]
    public void The_send_method_is_read_in_either_case(string written, SendMethod method)
    {
        Assert.Equal(method, LaserSettings.Parse($$"""{ "sendMethod": {{written}} }""").SendMethod);
    }

    [Theory]
    [InlineData("\"carrier pigeon\"")]
    [InlineData("7")]
    public void An_unknown_send_method_is_refused_when_the_file_is_read(string written)
    {
        JsonException error = Assert.Throws<JsonException>(() => LaserSettings.Parse($$"""{ "sendMethod": {{written}} }"""));

        Assert.Contains("sendMethod must be \"lpr\" or \"raw\".", error.Message);
    }
}
