using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>Checks that run over the whole catalog, so they cover each experiment as it arrives.</summary>
public class CatalogTests
{
    private static IEnumerable<(Experiment Experiment, int StepNumber, ExperimentStep Step)> SendingSteps()
    {
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            for (int i = 0; i < experiment.Steps.Count; i++)
            {
                if (experiment.Steps[i].Build != null) yield return (experiment, i + 1, experiment.Steps[i]);
            }
        }
    }

    private static LaserJob Build(Experiment experiment, ExperimentStep step) =>
        step.BuildJob(new ExperimentContext(new LaserSettings(), Values(experiment)));

    // Experiment 24 is about 20 MB at its defaults; 10 mm tall keeps the suite fast. Its full size is
    // checked by estimate in ChrisAsksExperiments2Tests.
    private static ExperimentValues Values(Experiment experiment) =>
        experiment.Number == 24
            ? new ExperimentValues(experiment, new Dictionary<string, IReadOnlyList<double>> { ["heightMm"] = [10] })
            : ExperimentValues.Defaults(experiment);

    [Fact]
    public void Numbers_run_1_to_n_without_gaps()
    {
        // Experiments arrive out of order during the build, so for now the numbers must only be
        // unique, ascending in the list and start at 1. The no-gaps check is added in the final gate task (Task 17).
        List<int> numbers = ExperimentCatalog.All.Select(e => e.Number).ToList();
        Assert.NotEmpty(numbers);
        Assert.Equal(1, numbers[0]);
        Assert.Equal(numbers.Distinct().Count(), numbers.Count);
        Assert.Equal(numbers.OrderBy(n => n).ToList(), numbers);
    }

    [Fact]
    public void A_retired_number_is_gone_and_is_not_used_again()
    {
        Assert.Equal([20, 23], ExperimentCatalog.Retired);
        Assert.All(ExperimentCatalog.Retired, n => Assert.DoesNotContain(ExperimentCatalog.All, e => e.Number == n));
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => ExperimentCatalog.Get(20));
        Assert.Equal("Experiment 20 is finished and has been taken out.", error.Message);
    }

    [Fact]
    public void Every_job_sends_its_settings_in_full_sets()
    {
        foreach ((Experiment experiment, int stepNumber, ExperimentStep step) in SendingSteps())
            Assert.True(SettingsBlockCheck.Problem(Build(experiment, step).Bytes) is null, $"Experiment {experiment.Number} step {stepNumber}");
    }

    [Fact]
    public void Every_sending_step_builds_with_default_settings_and_values()
    {
        Assert.NotEmpty(SendingSteps());
        foreach ((Experiment experiment, int stepNumber, ExperimentStep step) in SendingSteps())
        {
            LaserJob job = Build(experiment, step);
            Assert.True(job.Bytes.Length > 0, $"Experiment {experiment.Number} step {stepNumber} built an empty job.");
        }
    }

    [Fact]
    public void Every_job_decodes()
    {
        foreach ((Experiment experiment, int stepNumber, ExperimentStep step) in SendingSteps())
        {
            LaserJob job = Build(experiment, step);
            Exception? error = Record.Exception(() => JobDecoder.Decode(job.Bytes));
            Assert.True(error is null, $"Experiment {experiment.Number} step {stepNumber} does not decode: {error?.Message}");
        }
    }

    [Fact]
    public void Every_job_stays_within_the_default_limits()
    {
        ExperimentLimits limits = new();
        Assert.Contains(SendingSteps(), s => !s.Experiment.OnlyWhenChrisAsks);
        foreach ((Experiment experiment, int stepNumber, ExperimentStep step) in SendingSteps())
        {
            if (experiment.OnlyWhenChrisAsks) continue;
            LaserJob job = Build(experiment, step);
            string who = $"Experiment {experiment.Number} step {stepNumber}";
            DecodedJob decoded = JobDecoder.Decode(job.Bytes);
            foreach (PenSetting pen in decoded.Pens.Concat(decoded.Redefinitions.SelectMany(r => r)))
            {
                Assert.True(pen.SpeedTenths <= 900, $"{who}: speed {pen.SpeedTenths / 10.0} is above 90.");
                Assert.True(pen.PowerPercent <= 100, $"{who}: power {pen.PowerPercent} is above 100.");
            }

            IReadOnlyList<string> warnings = JobLimitCheck.Warnings(job, limits);
            Assert.True(warnings.Count == 0, $"{who}: {string.Join(" ", warnings)}");
        }
    }

    [Fact]
    public void Every_job_uses_at_most_16_settings()
    {
        // The header always holds exactly 16 pairs (unused ones are padded), so a count at or below 16
        // proves nothing. What this guards: no experiment adds extra header pairs, only 19 and 27
        // redefine pens mid-job, always 16 at a time, and no job selects more than 16 distinct pens.
        foreach ((Experiment experiment, int stepNumber, ExperimentStep step) in SendingSteps())
        {
            DecodedJob decoded = JobDecoder.Decode(Build(experiment, step).Bytes);
            string who = $"Experiment {experiment.Number} step {stepNumber}";
            Assert.True(decoded.Pens.Count == 16, $"{who} has {decoded.Pens.Count} header settings, not 16.");
            Assert.All(decoded.Redefinitions, sent => Assert.Equal(16, sent.Count));
            if (experiment.Number is not (19 or 27)) Assert.True(decoded.Redefinitions.Count == 0, $"{who} redefines settings during the job.");
            Assert.True(decoded.PenSelections.Distinct().Count() <= 16, $"{who} selects more than 16 distinct pens.");
        }
    }

    [Fact]
    public void Every_job_name_starts_with_E_number_S_step()
    {
        foreach ((Experiment experiment, int stepNumber, ExperimentStep step) in SendingSteps())
        {
            // Experiment 21 uses long names on purpose.
            if (experiment.Number == 21) continue;
            // Experiment 11 step 2 deliberately reuses step 1's name (E11S1Spot): identical bytes
            // are what trigger the repeat-send question.
            if (experiment.Number == 11 && stepNumber == 2) continue;
            string name = JobDecoder.Decode(Build(experiment, step).Bytes).Name;
            Assert.Matches($"^{experiment.StepCode(stepNumber)}[A-Za-z][A-Za-z0-9]*$", name);
        }
    }

    [Fact]
    public void Dad_text_has_no_problems()
    {
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            Assert.True(!DadText.Problems(experiment).Any(), $"Experiment {experiment.Number}: {string.Join(" ", DadText.Problems(experiment))}");
        }
    }

    [Fact]
    public void Every_parameter_default_is_within_its_own_range()
    {
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            foreach (ExperimentParameter parameter in experiment.Parameters)
            {
                string who = $"Experiment {experiment.Number} {parameter.Name}";
                Assert.InRange(parameter.Default.Count, parameter.MinCount, parameter.MaxCount);
                Assert.All(parameter.Default, v => Assert.True(v >= parameter.Min && v <= parameter.Max, $"{who}: {v} is outside {parameter.Min} to {parameter.Max}."));
            }
        }
    }

    [Fact]
    public void Too_big_an_override_fails_with_a_plain_message()
    {
        Experiment experiment = ExperimentCatalog.Get(9);
        // Built straight from the constructor, so the range check in ExperimentOverrides does not stop it first.
        ExperimentValues values = new(experiment, new Dictionary<string, IReadOnlyList<double>> { ["squareMm"] = [500] });
        ExperimentContext context = new(new LaserSettings(), values);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => experiment.Steps[0].BuildJob(context));
        Assert.Equal("This step does not fit on the table with these numbers. Tell Chris.", error.Message);
        Assert.DoesNotContain("LightBurn", error.Message);
        Assert.IsType<InvalidOperationException>(error.InnerException);
        Assert.Contains("off the", error.InnerException!.Message);
    }

    [Fact]
    public void Only_experiments_dad_runs_with_Chris_still_have_a_placeholder()
    {
        // Experiment 12's panel steps are a placeholder that is allowed: Chris is on the phone for that step.
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            if (experiment.OnlyWhenChrisAsks) continue;
            for (int i = 0; i < experiment.Steps.Count; i++)
            {
                ExperimentStep step = experiment.Steps[i];
                IEnumerable<string> dadReads = new[] { step.Title, step.Material }
                    .Concat(step.SetUp).Concat(step.WatchFor).Concat(step.IfSomethingGoesWrong ?? []);
                foreach (string line in dadReads)
                {
                    if (experiment.Number == 12 && line == CornersExperiment.PanelRampSteps) continue;
                    Assert.False(line.Contains("(Chris will tell you", StringComparison.Ordinal),
                        $"Experiment {experiment.Number} step {i + 1} has a placeholder but is not only-when-Chris-asks: {line}");
                }
            }
        }
    }

    [Fact]
    public void BuildJob_lets_other_refusals_through_unchanged()
    {
        Experiment experiment = ExperimentCatalog.Get(5);
        LaserSettings small = new() { WorkspaceWidthMm = 500, WorkspaceHeightMm = 300 };
        ExperimentContext context = new(small, ExperimentValues.Defaults(experiment));
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => experiment.Steps[0].BuildJob(context));
        Assert.Equal("This sheet needs the whole table (597 x 410 mm). The bed size in Settings is smaller. Tell Chris.", error.Message);
    }

    [Fact]
    public void BuildJob_on_a_step_that_sends_nothing_says_so()
    {
        Experiment experiment = ExperimentCatalog.Get(1);
        ExperimentStep silent = new("Look", "Nothing.", ["Look."], ["Look."], null);
        ExperimentContext context = new(new LaserSettings(), ExperimentValues.Defaults(experiment));
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => silent.BuildJob(context));
        Assert.Equal("This step sends nothing.", error.Message);
    }
}
