using MercuryLaser.Experiments;

namespace MercuryLaser.Tests.Experiments;

public class ExperimentOverridesTests
{
    private static Experiment Make(int number, params ExperimentParameter[] parameters) =>
        new(number, ExperimentGroup.Everyday, "Test", "", false, parameters, Array.Empty<ExperimentStep>());

    private static readonly Experiment Nine = Make(9,
        new ExperimentParameter("power", "How strong", ParameterUnit.Power, new double[] { 40 }, 1, 100),
        new ExperimentParameter("speeds", "How fast", ParameterUnit.Speed, new double[] { 2, 1 }, 0.1, 100, 1, 4));

    private static readonly Experiment Eight = Make(8,
        new ExperimentParameter("dpis", "Resolutions", ParameterUnit.Dpi, new double[] { 250, 500, 1000 }, 200, 1000, 3, 3));

    private static readonly IReadOnlyList<Experiment> Catalog = new[] { Eight, Nine };

    private static ExperimentOverrides Parse(string json) => ExperimentOverrides.Parse(json, Catalog);

    [Fact]
    public void No_file_means_defaults_and_no_problems()
    {
        string missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), ExperimentOverrides.FileName);
        ExperimentOverrides overrides = ExperimentOverrides.Load(missing);
        Assert.Empty(overrides.Problems);
        Assert.Equal(new ExperimentLimits(), overrides.Limits);
        Assert.False(overrides.ValuesFor(Nine).IsOverridden("power"));
    }

    [Fact]
    public void Comments_and_trailing_commas_are_allowed()
    {
        ExperimentOverrides overrides = Parse("""
            {
              // Chris's tries
              "9": { "power": 60, },
            }
            """);
        Assert.Empty(overrides.Problems);
        Assert.Equal(60, overrides.ValuesFor(Nine).One("power"));
    }

    [Fact]
    public void A_valid_override_changes_the_value_and_is_marked()
    {
        ExperimentOverrides overrides = Parse("""{ "9": { "speeds": [2, 1.5, 1, 0.8], "power": 100 } }""");
        Assert.Empty(overrides.Problems);
        ExperimentValues values = overrides.ValuesFor(Nine);
        Assert.Equal(new double[] { 2, 1.5, 1, 0.8 }, values.List("speeds"));
        Assert.Equal(100, values.One("power"));
        Assert.True(values.IsOverridden("speeds"));
        Assert.Contains("(changed by Chris)", values.Describe());
        Assert.False(overrides.ValuesFor(Eight).IsOverridden("dpis"));
    }

    [Fact]
    public void A_bare_number_counts_as_a_list_of_one()
    {
        ExperimentOverrides overrides = Parse("""{ "9": { "speeds": 1.5 } }""");
        Assert.Empty(overrides.Problems);
        Assert.Equal(new double[] { 1.5 }, overrides.ValuesFor(Nine).List("speeds"));
    }

    [Fact]
    public void Speed_above_the_limit_is_refused_and_the_experiment_keeps_its_defaults()
    {
        ExperimentOverrides overrides = Parse("""{ "9": { "power": 60, "speeds": [95] } }""");
        string problem = Assert.Single(overrides.Problems);
        Assert.Contains("Experiment 9", problem);
        Assert.Contains("speeds", problem);
        Assert.Contains("90", problem);
        ExperimentValues values = overrides.ValuesFor(Nine);
        Assert.Equal(40, values.One("power"));
        Assert.False(values.IsOverridden("speeds"));
    }

    [Fact]
    public void Raising_the_speed_limit_allows_it()
    {
        ExperimentOverrides overrides = Parse("""{ "limits": { "maxSpeed": 100 }, "9": { "speeds": [95] } }""");
        Assert.Empty(overrides.Problems);
        Assert.Equal(100, overrides.Limits.MaxSpeed);
        Assert.Equal(new double[] { 95 }, overrides.ValuesFor(Nine).List("speeds"));
    }

    [Fact]
    public void Power_above_the_limit_is_refused()
    {
        ExperimentOverrides overrides = Parse("""{ "limits": { "maxPower": 50 }, "9": { "power": 60 } }""");
        Assert.Contains("power", Assert.Single(overrides.Problems));
        Assert.False(overrides.ValuesFor(Nine).IsOverridden("power"));
    }

    [Fact]
    public void A_value_outside_the_parameter_range_is_refused()
    {
        ExperimentOverrides overrides = Parse("""{ "9": { "power": 0 } }""");
        Assert.Contains("between 1 and 100", Assert.Single(overrides.Problems));
    }

    [Fact]
    public void A_dpi_the_laser_lacks_is_refused_naming_the_six()
    {
        ExperimentOverrides overrides = Parse("""{ "8": { "dpis": [250, 400, 500] } }""");
        string problem = Assert.Single(overrides.Problems);
        Assert.Contains("400", problem);
        foreach (string dpi in new[] { "1000", "600", "500", "300", "250", "200" }) Assert.Contains(dpi, problem);
        Assert.False(overrides.ValuesFor(Eight).IsOverridden("dpis"));
    }

    [Fact]
    public void Speed_zero_is_refused()
    {
        ExperimentOverrides overrides = Parse("""{ "9": { "speeds": [0] } }""");
        Assert.Contains("0.1", Assert.Single(overrides.Problems));
        Assert.False(overrides.ValuesFor(Nine).IsOverridden("speeds"));
    }

    [Fact]
    public void A_list_of_the_wrong_length_is_refused()
    {
        ExperimentOverrides overrides = Parse("""{ "8": { "dpis": [250, 500] }, "9": { "speeds": [1, 2, 3, 4, 5] } }""");
        Assert.Equal(2, overrides.Problems.Count);
        Assert.Contains("Experiment 8 needs exactly 3 values for dpis.", overrides.Problems);
        Assert.Contains(overrides.Problems, p => p.StartsWith("Experiment 9 needs 1 to 4 values for speeds."));
    }

    [Fact]
    public void Something_that_is_not_a_number_is_refused()
    {
        ExperimentOverrides overrides = Parse("""{ "9": { "power": "high", "speeds": [1, "x"] } }""");
        Assert.Equal(2, overrides.Problems.Count);
        Assert.All(overrides.Problems, p => Assert.Contains("number", p));
    }

    [Fact]
    public void Unknown_experiment_and_unknown_name_are_each_reported()
    {
        ExperimentOverrides overrides = Parse("""{ "77": { "power": 5 }, "9": { "colour": 1, "power": 60 }, "ten": {} }""");
        Assert.Equal(3, overrides.Problems.Count);
        Assert.Contains(overrides.Problems, p => p.Contains("no experiment 77"));
        Assert.Contains(overrides.Problems, p => p.Contains("Experiment 9") && p.Contains("colour"));
        Assert.Contains(overrides.Problems, p => p.Contains("ten"));
        Assert.False(overrides.ValuesFor(Nine).IsOverridden("power"));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[1, 2]")]
    public void Invalid_json_gives_one_problem_and_defaults_everywhere(string json)
    {
        ExperimentOverrides overrides = Parse(json);
        string problem = Assert.Single(overrides.Problems);
        Assert.StartsWith("experiments.json could not be read: ", problem);
        Assert.EndsWith("Every experiment uses its own numbers.", problem);
        Assert.False(overrides.ValuesFor(Nine).IsOverridden("power"));
        Assert.Equal(new ExperimentLimits(), overrides.Limits);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("// note\npower = 60")]
    [InlineData("'9': 1")]
    [InlineData("/* open")]
    public void Bad_text_after_nothing_or_comments_is_still_reported(string json)
    {
        string problem = Assert.Single(Parse(json).Problems);
        Assert.StartsWith("experiments.json could not be read: ", problem);
    }

    [Theory]
    [InlineData("""{ "limits": { "maxSpeed": 100, "maxSpeed": 95 } }""")]
    [InlineData("""{ "limits": { "maxspeed": 100, "maxSpeed": 95 } }""")]
    public void A_repeated_limit_is_reported_and_the_usual_limits_used(string json)
    {
        ExperimentOverrides overrides = Parse(json);
        Assert.Contains(overrides.Problems, p => p.Contains("limits") && p.Contains("twice"));
        Assert.Equal(new ExperimentLimits(), overrides.Limits);
    }

    [Fact]
    public void An_empty_file_is_treated_as_no_overrides()
    {
        Assert.Empty(Parse("  ").Problems);
    }

    [Theory]
    [InlineData("""{ "9": { "power": 60 }, "9": { "power": 80 } }""")]
    [InlineData("""{ "9": { "speeds": [95] }, "9": { "power": 80 } }""")]
    [InlineData("""{ "9": { "power": 80 }, "9": { "speeds": [95] } }""")]
    [InlineData("""{ "9": { "power": 60 }, "09": { "power": 80 } }""")]
    public void A_repeated_experiment_is_reported_and_keeps_its_defaults(string json)
    {
        ExperimentOverrides overrides = Parse(json);
        Assert.Contains("Experiment 9 is in experiments.json twice, so it keeps its own numbers.", overrides.Problems);
        Assert.False(overrides.ValuesFor(Nine).IsOverridden("power"));
        Assert.False(overrides.ValuesFor(Nine).IsOverridden("speeds"));
    }

    [Theory]
    [InlineData("""{ "9": { "power": 60, "power": 70 } }""")]
    [InlineData("""{ "9": { "power": 60, "Power": 70 } }""")]
    public void A_repeated_setting_is_reported_and_the_experiment_keeps_its_defaults(string json)
    {
        ExperimentOverrides overrides = Parse(json);
        Assert.Contains(overrides.Problems, p => p.Contains("Experiment 9") && p.Contains("twice"));
        Assert.False(overrides.ValuesFor(Nine).IsOverridden("power"));
    }

    [Fact]
    public void Two_limits_blocks_are_reported_and_the_usual_limits_used()
    {
        ExperimentOverrides overrides = Parse("""{ "limits": { "maxSpeed": 100 }, "limits": { "maxSpeed": 95 } }""");
        Assert.Contains(overrides.Problems, p => p.Contains("limits") && p.Contains("twice"));
        Assert.Equal(new ExperimentLimits(), overrides.Limits);
    }

    [Fact]
    public void A_count_must_be_a_whole_number()
    {
        Experiment e = Make(5, new ExperimentParameter("passes", "Passes", ParameterUnit.Count, new double[] { 2 }, 1, 10));
        ExperimentOverrides bad = ExperimentOverrides.Parse("""{ "5": { "passes": 2.5 } }""", new[] { e });
        Assert.Contains("whole number", Assert.Single(bad.Problems));
        Assert.Empty(ExperimentOverrides.Parse("""{ "5": { "passes": 3 } }""", new[] { e }).Problems);
    }

    [Fact]
    public void A_file_with_only_comments_means_no_overrides_and_no_problems()
    {
        ExperimentOverrides overrides = Parse("// nothing yet\n  /* still nothing */\n");
        Assert.Empty(overrides.Problems);
        Assert.False(overrides.ValuesFor(Nine).IsOverridden("power"));
    }

    [Fact]
    public void Load_reads_a_file_from_a_path()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, """{ "limits": { "maxSpeed": 80 } }""");
        try
        {
            Assert.Equal(80, ExperimentOverrides.Load(path).Limits.MaxSpeed);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
