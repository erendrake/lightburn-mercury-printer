using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Experiments;

public class ExperimentTypesTests
{
    private static ExperimentStep Step(string setUp = "Put in the board.", string[]? watch = null, bool sends = true) =>
        new("Try it", "Plywood", new[] { setUp }, watch ?? new[] { "Look at it." },
            sends ? _ => new LaserJob(Array.Empty<byte>(), "") : null);

    private static Experiment Make(params ExperimentStep[] steps) => new(
        7, ExperimentGroup.Everyday, "Test", "", false,
        new[]
        {
            new ExperimentParameter("power", "How strong", ParameterUnit.Power, new double[] { 40 }, 1, 100),
            new ExperimentParameter("speed", "How fast", ParameterUnit.Speed, new double[] { 50, 20 }, 1, 90, 1, 4),
        },
        steps);

    [Fact]
    public void Job_names_are_E_number_S_step_word() =>
        Assert.Equal("E7S2AirOff", Make().JobName(2, "AirOff"));

    [Fact]
    public void Front_left_puts_the_bottom_edge_10_mm_from_the_front()
    {
        Point2 corner = ExperimentLayout.FrontLeftMm(new ExperimentContext(new LaserSettings(), ExperimentValues.Defaults(Make())), 100, 50);
        Assert.Equal(10, corner.X);
        Assert.Equal(410 - 10 - 50, corner.Y);
        Assert.Equal(500.0 / 25.4 * 10, ExperimentLayout.Px(new LaserSettings(), 10), 6);
    }

    [Fact]
    public void Values_report_defaults_and_overrides()
    {
        Experiment e = Make();
        ExperimentValues defaults = ExperimentValues.Defaults(e);
        Assert.Equal(40, defaults.One("power"));
        Assert.Equal(new double[] { 50, 20 }, defaults.List("speed"));
        Assert.False(defaults.IsOverridden("power"));
        Assert.Equal("power 40, speed 50 / 20", defaults.Describe());

        ExperimentValues changed = new(e, new Dictionary<string, IReadOnlyList<double>> { ["power"] = new double[] { 60 } });
        Assert.Equal(60, changed.One("power"));
        Assert.True(changed.IsOverridden("power"));
        Assert.False(changed.IsOverridden("speed"));
        Assert.Equal("power 60 (changed by Chris), speed 50 / 20", changed.Describe());
        Assert.Throws<InvalidOperationException>(() => defaults.One("speed"));
    }

    [Fact]
    public void Values_refuse_a_name_the_experiment_does_not_have()
    {
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            new ExperimentValues(Make(), new Dictionary<string, IReadOnlyList<double>> { ["colour"] = new double[] { 1 } }));
        Assert.Contains("colour", ex.Message);
    }

    [Fact]
    public void Values_keep_their_own_copy_of_a_list()
    {
        double[] list = { 60 };
        ExperimentValues values = new(Make(), new Dictionary<string, IReadOnlyList<double>> { ["power"] = list });
        list[0] = 99;
        Assert.Equal(60, values.One("power"));
    }

    [Fact]
    public void Dad_text_flags_banned_words()
    {
        List<string> problems = DadText.Problems(Make(Step(setUp: "Use pen 3."))).ToList();
        string problem = Assert.Single(problems);
        Assert.Equal("Experiment 7, step 1: \"pen\" in the setup.", problem);
        Assert.Empty(DadText.Problems(Make(Step(setUp: "Use the pencil, a Rasterized sheet."))));
    }

    [Theory]
    [InlineData("Use pens 1 to 3.", "pen")]
    [InlineData("Set it to 500dpi.", "DPI")]
    [InlineData("Set it to 500 dpi.", "DPI")]
    [InlineData("Use pen3.", "pen")]
    [InlineData("Two masks.", "mask")]
    [InlineData("Turn off the run-up.", "run-up")]
    public void Dad_text_flags_plurals_and_joined_forms(string setUp, string word)
    {
        string problem = Assert.Single(DadText.Problems(Make(Step(setUp: setUp))));
        Assert.Contains($"\"{word}\"", problem);
    }

    [Theory]
    [InlineData("Use a pencil.")]
    [InlineData("Put masking tape on it.")]
    public void Dad_text_lets_longer_words_through(string setUp) =>
        Assert.Empty(DadText.Problems(Make(Step(setUp: setUp))));

    [Fact]
    public void Dad_text_flags_a_banned_word_in_the_experiment_title()
    {
        Experiment e = Make(Step()) with { Title = "Pen test" };
        string problem = Assert.Single(DadText.Problems(e));
        Assert.Equal("Experiment 7: \"pen\" in the title.", problem);
    }

    [Fact]
    public void Dad_text_treats_blank_lines_as_empty()
    {
        List<string> problems = DadText.Problems(Make(Step(setUp: "  ", watch: new[] { "", " " }))).ToList();
        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("setup is empty"));
        Assert.Contains(problems, p => p.Contains("nothing to watch for"));
    }

    [Fact]
    public void Dad_text_flags_a_sending_step_with_no_watch_for()
    {
        Assert.Single(DadText.Problems(Make(Step(watch: Array.Empty<string>()))));
        Assert.Empty(DadText.Problems(Make(Step(watch: Array.Empty<string>(), sends: false))));
    }

    [Fact]
    public void Unknown_experiment_number_gives_a_plain_message()
    {
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => ExperimentCatalog.Get(99));
        Assert.Contains("There is no experiment 99.", ex.Message);
    }
}
