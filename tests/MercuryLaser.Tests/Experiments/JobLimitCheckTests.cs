using System.Text;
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
    // ---- probe forms (Task 13) ----

    private static readonly PixelPoint[] Square = [(100, 100), (300, 100), (300, 300), (100, 300), (100, 100)];

    private static readonly PenSetting Gentle = new(100, 10);

    private static LaserJob SeventeenthPen(bool select)
    {
        JobWriter writer = new(500, "T", [Gentle], new JobOptions { ExtraHeaderPens = [new PenSetting(950, 90)] });
        if (select) writer.CutPath(17, Square);
        writer.CutPath(1, Square);
        return new LaserJob(writer.Finish(null), "");
    }

    [Fact]
    public void A_selected_17th_pen_over_the_limit_is_named()
    {
        Assert.Equal(["This step runs at speed 95, above the limit of 90 in experiments.json.",
                      "This step runs at power 90, above the limit of 50 in experiments.json."],
            JobLimitCheck.Warnings(SeventeenthPen(select: true), new ExperimentLimits(MaxPower: 50)));
    }

    [Fact]
    public void An_unselected_17th_pen_over_the_limit_is_ignored()
    {
        Assert.Empty(JobLimitCheck.Warnings(SeventeenthPen(select: false), new ExperimentLimits(MaxPower: 50)));
    }

    private static LaserJob Redefined(IReadOnlyList<PenSetting> pairs)
    {
        JobWriter writer = new(500, "T", [Gentle]);
        writer.CutPath(1, Square);
        writer.RedefinePens(pairs);
        writer.CutPath(1, Square.Select(p => new PixelPoint(p.X + 400, p.Y)).ToArray());
        return new LaserJob(writer.Finish(null), "");
    }

    [Fact]
    public void One_pair_sent_again_over_the_limit_is_named()
    {
        Assert.Equal(["This step runs at speed 95, above the limit of 90 in experiments.json.",
                      "This step runs at power 90, above the limit of 50 in experiments.json."],
            JobLimitCheck.Warnings(Redefined([new PenSetting(950, 90)]), new ExperimentLimits(MaxPower: 50)));
    }

    [Fact]
    public void The_same_value_over_the_limit_is_named_once()
    {
        JobWriter writer = new(500, "T", [new PenSetting(950, 10)]);
        writer.CutPath(1, Square);
        writer.RedefinePens(Enumerable.Repeat(new PenSetting(950, 10), 16).ToArray());
        writer.CutPath(1, Square);
        LaserJob job = new(writer.Finish(null), "");

        Assert.Equal(["This step runs at speed 95, above the limit of 90 in experiments.json."],
            JobLimitCheck.Warnings(job, new ExperimentLimits()));
    }

    [Fact]
    public void Sixteen_pairs_sent_again_within_the_limits_give_no_warning()
    {
        Assert.Empty(JobLimitCheck.Warnings(Redefined(Enumerable.Repeat(new PenSetting(400, 40), 16).ToArray()), new ExperimentLimits(MaxPower: 50)));
    }

    [Fact]
    public void A_probe_job_within_the_limits_gives_no_warning()
    {
        JobWriter writer = new(500, "T", [Gentle, Gentle]);
        writer.CutPath(1, Square);
        foreach (ShapeProbe probe in Enum.GetValues<ShapeProbe>())
            writer.Probe(probe, 2, new PixelPoint(600, 600), 100);
        LaserJob job = new(writer.Finish(700), "");

        Assert.Empty(JobLimitCheck.Warnings(job, new ExperimentLimits()));
        Assert.Equal(["This step runs at power 10, above the limit of 5 in experiments.json."],
            JobLimitCheck.Warnings(job, new ExperimentLimits(MaxPower: 5)));
    }

    [Fact]
    public void A_relative_start_job_is_read_like_any_other()
    {
        JobWriter writer = new(500, "T", [new PenSetting(950, 10)], new JobOptions { RelativeStart = true });
        writer.CutPath(1, Square);
        LaserJob job = new(writer.Finish(null), "");

        Assert.Equal(["This step runs at speed 95, above the limit of 90 in experiments.json."],
            JobLimitCheck.Warnings(job, new ExperimentLimits()));
    }
    // ---- the check fails closed (fix round 2) ----

    private const string Unreadable = "This step has a speed or power the check cannot read. Tell Chris.";
    private const string NoSetting = "This step uses a setting the check cannot find. Tell Chris.";
    private const string BadLimits = "The limits in experiments.json cannot be used to check this step. Tell Chris.";
    private const string Speed95 = "This step runs at speed 95, above the limit of 90 in experiments.json.";

    private static LaserJob CutWith(IReadOnlyList<PenSetting> pens, int pen, JobOptions? options = null, IReadOnlyList<PenSetting>? sentAgain = null)
    {
        JobWriter writer = new(500, "T", pens, options);
        writer.CutPath(pen, Square);
        if (sentAgain is not null)
        {
            writer.RedefinePens(sentAgain);
            writer.CutPath(pen, Square);
        }

        return new LaserJob(writer.Finish(null), "");
    }

    [Fact]
    public void A_negative_air_mask_still_ends_the_header()
    {
        LaserJob job = CutWith([Gentle], 1, new JobOptions { AirMask = -1 }, [new PenSetting(950, 90)]);

        Assert.Contains(Speed95, JobLimitCheck.Warnings(job, new ExperimentLimits()));
    }

    [Fact]
    public void A_negative_speed_keeps_the_pens_in_place_and_is_named()
    {
        LaserJob job = CutWith([new PenSetting(-5, 0), new PenSetting(950, 90), Gentle], 2);
        IReadOnlyList<string> warnings = JobLimitCheck.Warnings(job, new ExperimentLimits());

        Assert.Contains(Speed95, warnings);
        Assert.Contains(Unreadable, warnings);
    }

    [Fact]
    public void A_negative_power_is_named()
    {
        Assert.Equal([Unreadable], JobLimitCheck.Warnings(CutWith([new PenSetting(100, -5)], 1), new ExperimentLimits()));
    }

    [Fact]
    public void A_negative_pair_sent_again_is_named()
    {
        LaserJob job = CutWith([Gentle], 1, sentAgain: [new PenSetting(-5, 10)]);

        Assert.Equal([Unreadable], JobLimitCheck.Warnings(job, new ExperimentLimits()));
    }

    [Fact]
    public void Pen_zero_is_named()
    {
        Assert.Equal([NoSetting], JobLimitCheck.Warnings(CutWith([Gentle], 0), new ExperimentLimits()));
    }

    [Theory]
    [InlineData(double.NaN, 90)]
    [InlineData(100, double.NaN)]
    [InlineData(-1, 90)]
    [InlineData(100, -1)]
    public void Limits_that_cannot_be_used_make_every_job_warn(double maxPower, double maxSpeed)
    {
        Assert.Contains(BadLimits, JobLimitCheck.Warnings(CutWith([Gentle], 1), new ExperimentLimits(maxPower, maxSpeed)));
    }
    // A row header ESC*b<n>W whose digits are swapped for these, in an otherwise good job.
    private static LaserJob WithRowLength(string? digits)
    {
        JobWriter writer = new(250, "T", [Gentle]);
        writer.FillRect(1, 100, 100, 16, 4);
        byte[] bytes = writer.Finish(null);
        if (digits is null) return new LaserJob(bytes, "");
        byte[] rowStart = [0x1B, (byte)'*', (byte)'b'];
        int at = bytes.AsSpan().IndexOf(rowStart);
        Assert.True(at >= 0, "the job has a row");
        int digitsEnd = Array.IndexOf(bytes, (byte)'W', at);
        byte[] changed = [.. bytes[..(at + 3)], .. Encoding.ASCII.GetBytes(digits), .. bytes[digitsEnd..]];
        return new LaserJob(changed, "");
    }

    [Fact]
    public void A_good_row_reads()
    {
        Assert.Empty(JobLimitCheck.Warnings(WithRowLength(null), new ExperimentLimits()));
    }

    [Theory]
    [InlineData("99999999999999999999999")]
    [InlineData("2147483648")]
    [InlineData("2147483647")]
    public void A_row_length_that_cannot_be_read_fails_closed(string digits)
    {
        IReadOnlyList<string> warnings = JobLimitCheck.Warnings(WithRowLength(digits), new ExperimentLimits());

        Assert.Contains("This step has a part the check cannot read. Tell Chris.", warnings);
    }
}
