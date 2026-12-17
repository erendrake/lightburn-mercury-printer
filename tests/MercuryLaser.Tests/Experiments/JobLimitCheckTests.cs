using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;

namespace MercuryLaser.Tests.Experiments;

public sealed class JobLimitCheckTests
{
    private static LaserJob FirstJob(int number)
    {
        Experiment experiment = ExperimentCatalog.Get(number);
        ExperimentContext context = new(new LaserSettings(), ExperimentValues.Defaults(experiment));
        return experiment.Steps.First(s => s.Build is not null).Build!(context);
    }

    [Fact]
    public void A_job_within_the_limits_has_no_warnings()
    {
        Assert.Empty(JobLimitCheck.Warnings(FirstJob(1), new ExperimentLimits()));
    }

    [Fact]
    public void A_job_above_the_limits_is_named_in_plain_words()
    {
        IReadOnlyList<string> warnings = JobLimitCheck.Warnings(FirstJob(1), new ExperimentLimits(MaxPower: 1, MaxSpeed: 0.1));

        Assert.Contains(warnings, w => w.StartsWith("This step runs at speed ") && w.EndsWith(", above the limit of 0.1 in experiments.json."));
        Assert.Contains(warnings, w => w.StartsWith("This step runs at power ") && w.EndsWith(", above the limit of 1 in experiments.json."));
    }
}
