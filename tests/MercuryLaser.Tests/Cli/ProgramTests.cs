using MercuryLaser.Cli;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.LightBurn.Api;
using MercuryLaser.Machine;
using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Cli;

/// <summary>
/// The command line, run in-process. Each test works in its own temporary folder and
/// keeps its logs and settings there. The only sends go to a stand-in on this machine.
/// </summary>
public sealed class ProgramTests : IDisposable
{
    private readonly TempFolder _folder = new();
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
        _folder.Dispose();
    }

    /// <summary>Runs a command with its settings, logs and history in this test's own folder.</summary>
    private int Run(string[] args) => Program.Run(args, new AppPaths(InFolder("app")));

    private string InFolder(string name) => _folder.File(name);

    [Fact]
    public void No_arguments_prints_the_usage_and_returns_2()
    {
        Assert.Equal(2, Run([]));
        Assert.Contains("mercury make", _out.ToString());
        Assert.Contains("mercury convert", _out.ToString());
    }

    [Theory]
    [InlineData("--version")]
    [InlineData("version")]
    public void Version_prints_the_version(string argument)
    {
        Assert.Equal(0, Run([argument]));

        // The tests are built on someone's own machine or with CI's number; either way, no commit after a "+".
        Assert.Matches(@"^mercury \d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?\r?\n$", _out.ToString());
    }

    [Fact]
    public void An_unknown_command_prints_the_usage()
    {
        Assert.Equal(2, Run(["burn-everything"]));
        Assert.Contains("Usage:", _out.ToString());
    }

    [Fact]
    public void Convert_without_a_file_prints_the_usage()
    {
        Assert.Equal(2, Run(["convert", "--send"]));
    }

    [Fact]
    public void Make_writes_the_job_and_its_legend_and_prints_the_legend()
    {
        string job = InFolder("pattern.prn");

        Assert.Equal(0, Run(["make", "-o", job]));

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

        Assert.Equal(0, Run(["make", "--config", config, "-o", InFolder("small.prn")]));

        Assert.DoesNotContain("cutout", _out.ToString());
    }

    [Fact]
    public void Convert_writes_the_job_next_to_the_drawing_by_default()
    {
        string drawing = InFolder("sign.lbrn2");
        File.Copy(TestFiles.PathTo(TestFiles.LightBurnProject), drawing);

        Assert.Equal(0, Run(["convert", drawing]));

        Assert.True(File.Exists(InFolder("sign.prn")));
        Assert.Contains("C03         Fill", _out.ToString());
        Assert.Equal("sign", JobDecoder.Decode(File.ReadAllBytes(InFolder("sign.prn"))).Name);
    }

    [Fact]
    public void Convert_writes_where_o_says()
    {
        string job = InFolder("elsewhere.prn");

        Assert.Equal(0, Run(["convert", TestFiles.PathTo(TestFiles.LightBurnProject), "-o", job]));

        Assert.True(File.Exists(job));
    }

    [Fact]
    public void Page_chooses_which_page_of_a_LightBurn_file_is_converted()
    {
        string pageOne = InFolder("one.prn"), saved = InFolder("saved.prn");
        string drawing = TestFiles.PathTo(TestFiles.ThreePageLightBurnProject);

        Assert.Equal(0, Run(["convert", drawing, "--page", "1", "-o", pageOne]));
        Assert.Contains("page 1 of 3, \"Page 1\" only", _out.ToString());
        Assert.Equal(0, Run(["convert", drawing, "-o", saved]));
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

        Assert.Equal(1, Run(["convert", drawing, "--page", page, "-o", InFolder("x.prn")]));
        Assert.Equal(message, _error.ToString().Trim());
        Assert.False(File.Exists(InFolder("x.prn")));
    }

    [Fact]
    public void A_file_we_cannot_read_is_an_error_message_and_exit_code_1_not_a_crash()
    {
        Assert.Equal(1, Run(["convert", InFolder("drawing.svg")]));
        Assert.StartsWith("Error: Don't know how to read \".svg\" files.", _error.ToString());
    }

    [Fact]
    public void A_missing_file_is_an_error_message_and_exit_code_1()
    {
        Assert.Equal(1, Run(["convert", InFolder("nowhere.lbrn2")]));
        Assert.StartsWith("Error: ", _error.ToString());
    }

    [Fact]
    public void A_settings_file_with_a_mistake_is_an_error_message_and_exit_code_1()
    {
        string config = InFolder("broken.json");
        File.WriteAllText(config, "{ \"dpi\": }");

        Assert.Equal(1, Run(["make", "--config", config, "-o", InFolder("x.prn")]));
        Assert.StartsWith("Error: ", _error.ToString());
    }

    [Fact]
    public void Send_with_the_placeholder_queue_name_is_refused_before_anything_is_sent()
    {
        string job = InFolder("job.prn");
        File.WriteAllBytes(job, [1, 2, 3]);
        string config = InFolder("defaults.json");
        File.WriteAllText(config, "{ }");

        Assert.Equal(1, Run(["send", job, "--config", config]));
        Assert.Contains("queue name has not been set yet", _error.ToString());
    }

    [Fact]
    public void A_job_sent_from_the_command_line_is_in_the_send_log_like_one_from_the_window()
    {
        using FakePrintServer server = FakePrintServer.Raw();
        string config = InFolder("raw.json");
        File.WriteAllText(config, $$"""{ "host": "127.0.0.1", "sendMethod": "raw", "rawPort": {{server.Port}} }""");
        string job = InFolder("pattern.prn");

        Assert.Equal(0, Run(["make", "--send", "--config", config, "-o", job]));
        server.WaitUntilDone();

        byte[] sent = File.ReadAllBytes(job);
        Assert.Equal(sent, server.Data);
        SendLog log = new(new AppPaths(InFolder("app")).SentFolder);
        Assert.Equal(Path.GetFullPath(job), Assert.Single(log.Read()).File);
        Assert.NotNull(log.SentJustNow(sent, SendConcerns.JustSentWindow));      // so the window asks before sending it again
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

    // ---- mercury experiment: writes files only, never sends. ----

    private static ExperimentOverrides Overrides(string json) => ExperimentOverrides.Parse(json, ExperimentCatalog.All);

    [Fact]
    public void Experiment_list_prints_every_experiment()
    {
        Assert.Equal(0, ExperimentCommand.List(Overrides("")));

        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            string version = experiment.Version > 1 ? $" (version {experiment.Version})" : "";
            Assert.Contains($"{experiment.Number}. {experiment.Title}{version}  [{experiment.Group.Heading()}]", _out.ToString());
        }
    }

    [Fact]
    public void Experiment_list_marks_overrides_and_prints_problems_first()
    {
        ExperimentParameter parameter = ExperimentCatalog.Get(1).Parameters[0];
        double other = parameter.Default[0] == 20 ? 30 : 20;
        string json = "{ \"1\": { \"" + parameter.Name + "\": " + other + " }, \"99\": { } }";

        Assert.Equal(0, ExperimentCommand.List(Overrides(json)));

        string text = _out.ToString();
        Assert.StartsWith("experiments.json mentions experiment 99", text);
        Assert.Contains("(changed in experiments.json)", text);
    }

    [Fact]
    public void Experiment_writes_one_prn_per_sending_step()
    {
        Experiment experiment = ExperimentCatalog.Get(19);
        int sending = experiment.Steps.Count(s => s.Build is not null);

        Assert.Equal(0, ExperimentCommand.Write(new LaserSettings(), Overrides(""), "19", null, null, _folder.Path));

        string[] files = Directory.GetFiles(_folder.Path, "E19V3S*.prn");
        Assert.Equal(sending, files.Length);
        foreach (string file in files) Assert.NotEmpty(JobDecoder.Decode(File.ReadAllBytes(file)).PenSelections);
        Assert.DoesNotContain("Sending", _out.ToString());
    }

    [Fact]
    public void Experiment_with_a_step_and_o_writes_just_that_step_where_o_says()
    {
        string job = InFolder("one.prn");

        Assert.Equal(0, Run(["experiment", "1", "1", "-o", job]));

        Assert.True(File.Exists(job));
    }

    [Fact]
    public void A_step_after_an_option_is_still_the_step()
    {
        string config = InFolder("defaults.json");
        File.WriteAllText(config, "{ }");
        string job = InFolder("two.prn");

        Assert.Equal(0, Run(["experiment", "26", "--config", config, "2", "-o", job]));

        Assert.Equal(ExperimentCatalog.Get(26).Steps[1].Title, ExperimentTitleOf(_out.ToString()));
        Assert.True(File.Exists(job));
    }

    private static string ExperimentTitleOf(string output)
    {
        string line = output.Split(Environment.NewLine).First(l => l.StartsWith("Step "));
        return line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..];
    }

    [Fact]
    public void More_than_a_number_and_a_step_prints_the_usage()
    {
        Assert.Equal(2, Run(["experiment", "3", "2", "1"]));
        Assert.Contains("Usage:", _out.ToString());
    }

    [Fact]
    public void Experiment_with_send_is_refused_and_sends_nothing()
    {
        Assert.Equal(2, Run(["experiment", "1", "--send"]));

        Assert.Contains("Experiments are sent from the Experiments window, not from here.", _out.ToString());
        Assert.DoesNotContain("Sending", _out.ToString());
    }

    [Fact]
    public void Unknown_experiment_number_exits_1_with_the_plain_message()
    {
        Assert.Equal(1, Run(["experiment", "999"]));

        Assert.StartsWith("Error: There is no experiment 999.", _error.ToString());
    }

    [Fact]
    public void A_step_that_does_not_exist_exits_1_with_the_plain_message()
    {
        Assert.Equal(1, Run(["experiment", "1", "99"]));

        Assert.Contains("has steps 1 to", _error.ToString());
    }

    [Fact]
    public void A_job_above_the_limits_in_experiments_json_is_still_written_with_a_warning_after_its_heading()
    {
        ExperimentOverrides limits = Overrides("""{ "limits": { "maxSpeed": 0.1, "maxPower": 1 } }""");

        Assert.Equal(0, ExperimentCommand.Write(new LaserSettings(), limits, "1", "1", null, _folder.Path));

        string text = _out.ToString();
        Assert.True(File.Exists(InFolder("E1V2S1.prn")));
        Assert.Contains("above the limit of 0.1 in experiments.json.", text);
        Assert.Contains("above the limit of 1 in experiments.json.", text);
        Assert.True(text.IndexOf("Step 1:", StringComparison.Ordinal) < text.IndexOf("This step runs at", StringComparison.Ordinal));
    }

    [Fact]
    public void A_step_that_sends_nothing_says_so_and_writes_no_file()
    {
        ExperimentStep nothing = new("Look", "", [], [], null);
        ExperimentStep sends = new("Burn", "", [], [], _ => new LaserJob(new JobWriter(250, "T1S2Test", [new PenSetting(500, 10)]).Finish(null), "report"));
        Experiment experiment = new(900, ExperimentGroup.Everyday, "Test only", "", false, [], [nothing, sends]);

        Assert.Equal(0, ExperimentCommand.Write(new LaserSettings(), Overrides(""), experiment, "1", null, _folder.Path));
        Assert.Contains("Step 1 sends nothing.", _out.ToString());
        Assert.Empty(Directory.GetFiles(_folder.Path, "*.prn"));

        Assert.Equal(0, ExperimentCommand.Write(new LaserSettings(), Overrides(""), experiment, null, null, _folder.Path));
        Assert.Equal(["E900S2.prn"], Directory.GetFiles(_folder.Path, "*.prn").Select(Path.GetFileName));
    }

    [Fact]
    public void Make_with_front_to_back_starts_at_the_front_of_the_pattern()
    {
        string usual = InFolder("usual.prn"), reversed = InFolder("reversed.prn");

        Assert.Equal(0, Run(["make", "-o", usual]));
        Assert.Equal(0, Run(["make", "--front-to-back", "-o", reversed]));

        List<DecodedRow> usualRows = JobDecoder.Decode(File.ReadAllBytes(usual)).Rows;
        List<DecodedRow> reversedRows = JobDecoder.Decode(File.ReadAllBytes(reversed)).Rows;
        Assert.True(reversedRows[0].Y > usualRows[0].Y);
        Assert.Equal(usualRows.Max(r => r.Y), reversedRows[0].Y);
    }
}
