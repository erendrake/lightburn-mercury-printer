using MercuryLaser.Cli;
using MercuryLaser.Configuration;
using MercuryLaser.LightBurn.Api;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Cli;

/// <summary>
/// The command line, run in-process. Each test works in its own temporary folder and
/// never uses --send, so nothing goes near a network.
/// </summary>
public sealed class ProgramTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mercury-cli-").FullName;
    private readonly TextWriter _realOut = Console.Out;
    private readonly TextWriter _realError = Console.Error;
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();

    public ProgramTests()
    {
        Console.SetOut(_out);
        Console.SetError(_error);
    }

    public void Dispose()
    {
        Console.SetOut(_realOut);
        Console.SetError(_realError);
        Directory.Delete(_folder, recursive: true);
    }

    private string InFolder(string name) => Path.Combine(_folder, name);

    [Fact]
    public void No_arguments_prints_the_usage_and_returns_2()
    {
        Assert.Equal(2, Program.Main([]));
        Assert.Contains("mercury make", _out.ToString());
        Assert.Contains("mercury convert", _out.ToString());
    }

    [Fact]
    public void An_unknown_command_prints_the_usage()
    {
        Assert.Equal(2, Program.Main(["burn-everything"]));
        Assert.Contains("Usage:", _out.ToString());
    }

    [Fact]
    public void Convert_without_a_file_prints_the_usage()
    {
        Assert.Equal(2, Program.Main(["convert", "--send"]));
    }

    [Fact]
    public void Make_writes_the_job_and_its_legend_and_prints_the_legend()
    {
        string job = InFolder("pattern.prn");

        Assert.Equal(0, Program.Main(["make", "-o", job]));

        Assert.Equal(13, JobDecoder.Decode(File.ReadAllBytes(job)).PenSelections.Count);
        Assert.Contains(" 13  cutout", File.ReadAllText(InFolder("pattern.legend.txt")));
        Assert.Contains(" 13  cutout", _out.ToString());
        Assert.Contains($"Wrote {job}", _out.ToString());
        Assert.DoesNotContain("Sending", _out.ToString());
    }

    [Fact]
    public void Make_reads_the_settings_file_named_with_config()
    {
        string config = InFolder("small.json");
        File.WriteAllText(config, """{ "cutout": { "enabled": false } }""");

        Assert.Equal(0, Program.Main(["make", "--config", config, "-o", InFolder("small.prn")]));

        Assert.DoesNotContain("cutout", _out.ToString());
    }

    [Fact]
    public void Convert_writes_the_job_next_to_the_drawing_by_default()
    {
        string drawing = InFolder("sign.lbrn2");
        File.Copy(TestFiles.PathTo(TestFiles.LightBurnProject), drawing);

        Assert.Equal(0, Program.Main(["convert", drawing]));

        Assert.True(File.Exists(InFolder("sign.prn")));
        Assert.Contains("C03         Fill", _out.ToString());
        Assert.Equal("sign", JobDecoder.Decode(File.ReadAllBytes(InFolder("sign.prn"))).Name);
    }

    [Fact]
    public void Convert_writes_where_o_says()
    {
        string job = InFolder("elsewhere.prn");

        Assert.Equal(0, Program.Main(["convert", TestFiles.PathTo(TestFiles.LightBurnProject), "-o", job]));

        Assert.True(File.Exists(job));
    }

    [Fact]
    public void Page_chooses_which_page_of_a_LightBurn_file_is_converted()
    {
        string pageOne = InFolder("one.prn"), saved = InFolder("saved.prn");
        string drawing = TestFiles.PathTo(TestFiles.ThreePageLightBurnProject);

        Assert.Equal(0, Program.Main(["convert", drawing, "--page", "1", "-o", pageOne]));
        Assert.Contains("page 1 of 3, \"Page 1\" only", _out.ToString());
        Assert.Equal(0, Program.Main(["convert", drawing, "-o", saved]));
        Assert.Contains("page 3 of 3, \"Hi Claude, here is a 3rd page\" only", _out.ToString());

        Assert.NotEqual(File.ReadAllBytes(pageOne), File.ReadAllBytes(saved));
    }

    [Theory]
    [InlineData("0", "Error: --page needs a page number, 1 for the first page. \"0\" is not one.")]
    [InlineData("back", "Error: --page needs a page number, 1 for the first page. \"back\" is not one.")]
    [InlineData("4", "Error: This LightBurn file has 3 pages (Page 1, Page 2, Hi Claude, here is a 3rd page). There is no page 4.")]
    public void A_page_that_is_not_there_is_an_error_message(string page, string message)
    {
        string drawing = TestFiles.PathTo(TestFiles.ThreePageLightBurnProject);

        Assert.Equal(1, Program.Main(["convert", drawing, "--page", page, "-o", InFolder("x.prn")]));
        Assert.Equal(message, _error.ToString().Trim());
        Assert.False(File.Exists(InFolder("x.prn")));
    }

    [Fact]
    public void A_file_we_cannot_read_is_an_error_message_and_exit_code_1_not_a_crash()
    {
        Assert.Equal(1, Program.Main(["convert", InFolder("drawing.svg")]));
        Assert.StartsWith("Error: Don't know how to read \".svg\" files.", _error.ToString());
    }

    [Fact]
    public void A_missing_file_is_an_error_message_and_exit_code_1()
    {
        Assert.Equal(1, Program.Main(["convert", InFolder("nowhere.lbrn2")]));
        Assert.StartsWith("Error: ", _error.ToString());
    }

    [Fact]
    public void A_settings_file_with_a_mistake_is_an_error_message_and_exit_code_1()
    {
        string config = InFolder("broken.json");
        File.WriteAllText(config, "{ \"dpi\": }");

        Assert.Equal(1, Program.Main(["make", "--config", config, "-o", InFolder("x.prn")]));
        Assert.StartsWith("Error: ", _error.ToString());
    }

    [Fact]
    public void Send_with_the_placeholder_queue_name_is_refused_before_anything_is_sent()
    {
        string job = InFolder("job.prn");
        File.WriteAllBytes(job, [1, 2, 3]);
        string config = InFolder("defaults.json");
        File.WriteAllText(config, "{ }");

        Assert.Equal(1, Program.Main(["send", job, "--config", config]));
        Assert.Contains("queue name has not been set yet", _error.ToString());
    }

    // ---- mercury lightburn: only the wording is tested. Nothing here talks to LightBurn. ----

    [Fact]
    public void A_machine_that_matches_is_described_with_a_word_about_the_origin()
    {
        string text = Program.DescribeMachine(new LightBurnDeviceInfo("Mercury", 597, 410), new LaserSettings());

        Assert.Contains("LightBurn's machine: \"Mercury\", working size reported as 597 x 410, distance units not reported.", text);
        Assert.Contains("That matches the settings (597 x 410 mm).", text);
        Assert.Contains("The origin corner is not checked here: each saved file says which corner it was drawn for", text);
    }

    [Fact]
    public void A_machine_that_does_not_match_is_called_out()
    {
        string text = Program.DescribeMachine(new LightBurnDeviceInfo("Diode", 300, 200), new LaserSettings());

        Assert.Contains("NOT SET UP RIGHT. LightBurn's machine \"Diode\" is set to 300 x 200 mm.", text);
    }

    [Fact]
    public void The_machine_line_shows_the_units_LightBurn_named_so_surprises_can_be_seen()
    {
        string text = Program.DescribeMachine(new LightBurnDeviceInfo("Murcury", 597, 410, "in"), new LaserSettings());

        Assert.Contains("working size reported as 597 x 410, distance units \"in\".", text);
        Assert.Contains("That matches the settings", text);
    }

    [Fact]
    public void A_machine_that_could_not_be_read_is_reported_as_not_checked()
    {
        Assert.Contains("Not checked.", Program.DescribeMachine(null, new LaserSettings()));
        Assert.Contains("Not checked.", Program.DescribeMachine(new LightBurnDeviceInfo("Mercury", null, null), new LaserSettings()));
    }

    [Fact]
    public void Make_with_front_to_back_starts_at_the_front_of_the_pattern()
    {
        string usual = InFolder("usual.prn"), reversed = InFolder("reversed.prn");

        Assert.Equal(0, Program.Main(["make", "-o", usual]));
        Assert.Equal(0, Program.Main(["make", "--front-to-back", "-o", reversed]));

        List<DecodedRow> usualRows = JobDecoder.Decode(File.ReadAllBytes(usual)).Rows;
        List<DecodedRow> reversedRows = JobDecoder.Decode(File.ReadAllBytes(reversed)).Rows;
        Assert.True(reversedRows[0].Y > usualRows[0].Y);
        Assert.Equal(usualRows.Max(r => r.Y), reversedRows[0].Y);
    }
}
