using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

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

    // Pen 1 runs at speed 95 and power 90; pen 2 at speed 40, power 20. Unused header pens are speed 50, power 0.
    private static LaserJob TwoPens(int speed1, int power1, bool selectPen1, bool fill = false)
    {
        JobWriter writer = new(250, "T", [new PenSetting(speed1, power1), new PenSetting(400, 20)]);
        if (fill) writer.FillRect(2, 100, 100, 80, 80);
        else writer.CutPath(2, [new PixelPoint(100, 100), new PixelPoint(300, 100)]);
        if (selectPen1)
        {
            if (fill) writer.FillRect(1, 400, 100, 80, 80);
            else writer.CutPath(1, [new PixelPoint(100, 200), new PixelPoint(300, 200)]);
        }

        return new LaserJob(writer.Finish(null), "");
    }

    [Fact]
    public void A_pen_over_the_speed_limit_that_is_never_selected_is_ignored()
    {
        Assert.Empty(JobLimitCheck.Warnings(TwoPens(950, 10, selectPen1: false), new ExperimentLimits()));
    }

    [Fact]
    public void A_selected_pen_over_the_speed_limit_is_named_exactly()
    {
        Assert.Equal(["This step runs at speed 95, above the limit of 90 in experiments.json."],
            JobLimitCheck.Warnings(TwoPens(950, 10, selectPen1: true), new ExperimentLimits()));
    }

    [Fact]
    public void A_pen_over_the_power_limit_that_is_never_selected_is_ignored()
    {
        Assert.Empty(JobLimitCheck.Warnings(TwoPens(500, 90, selectPen1: false), new ExperimentLimits(MaxPower: 50)));
    }

    [Fact]
    public void A_selected_pen_over_the_power_limit_is_named_exactly()
    {
        Assert.Equal(["This step runs at power 90, above the limit of 50 in experiments.json."],
            JobLimitCheck.Warnings(TwoPens(500, 90, selectPen1: true), new ExperimentLimits(MaxPower: 50)));
    }

    [Fact]
    public void Engraved_rows_are_skipped_so_a_fill_job_is_read_correctly()
    {
        Assert.Empty(JobLimitCheck.Warnings(TwoPens(950, 10, selectPen1: false, fill: true), new ExperimentLimits()));
        Assert.Equal(["This step runs at speed 95, above the limit of 90 in experiments.json."],
            JobLimitCheck.Warnings(TwoPens(950, 10, selectPen1: true, fill: true), new ExperimentLimits()));
    }
}
