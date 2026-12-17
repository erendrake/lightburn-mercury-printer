using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>The "only when Chris asks" experiments. Their job forms are guesses; none has run on the laser.</summary>
public class ChrisAsksExperimentsTests
{
    private static LaserJob BuildStep(Experiment experiment, int step, Dictionary<string, IReadOnlyList<double>>? overrides = null)
    {
        ExperimentValues values = new(experiment, overrides ?? new Dictionary<string, IReadOnlyList<double>>());
        return experiment.Steps[step].Build!(new ExperimentContext(new LaserSettings(), values));
    }

    private static double Mm(int pixels, int dpi) => pixels * 25.4 / dpi;

    /// <summary>The distinct levels burned in each 5 mm band of experiment 23's ramp, left to right.</summary>
    private static List<SortedSet<byte>> BandLevels(DecodedJob job, int dpi = 500)
    {
        int xOffset = MercuryMachine.XOffset(dpi);
        List<SortedSet<byte>> bands = Enumerable.Range(0, 10).Select(_ => new SortedSet<byte>()).ToList();
        foreach (DecodedRow row in job.Rows)
        {
            for (int i = 0; i < row.Pixels.Length; i++)
            {
                if (row.Pixels[i] == 0) continue;
                double mm = (row.Left + i - xOffset + 0.5) * 25.4 / dpi;   // the pixel's centre
                bands[(int)Math.Floor((mm - 30) / 5)].Add(row.Pixels[i]);
            }
        }
        return bands;
    }

    [Fact]
    public void Experiment_23_has_ten_rising_bands()
    {
        Experiment e = GrayRampExperiment.Create();
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0).Bytes);

        Assert.Contains("ESC%D", job.Commands);
        Assert.DoesNotContain("ESC%A", job.Commands);
        Assert.All(job.Rows, row => Assert.True(row.Gray));
        Assert.All(job.Rows, row => Assert.Equal(1, row.Pen));
        Assert.Equal(new PenSetting(200, 50), job.Pens[0]);
        Assert.Empty(job.Cuts);

        List<SortedSet<byte>> bands = BandLevels(job);
        Assert.Empty(bands[0]);                                          // level 0: left blank
        for (int i = 1; i < 10; i++) Assert.Equal([(byte)(11 * i)], bands[i]);
    }

    [Fact]
    public void Experiment_23_sits_front_left_and_is_20_mm_tall()
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(GrayRampExperiment.Create(), 0).Bytes);
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);
        int xOffset = MercuryMachine.XOffset(500);

        // The first band is blank, so the burned part starts at the second band, 35 mm in.
        Assert.InRange(Mm(left - xOffset, 500), 34.9, 35.1);
        Assert.InRange(Mm(right + 1 - xOffset, 500), 79.9, 80.1);
        Assert.InRange(Mm(bottom + 1, 500), 389, 391);
        Assert.InRange(Mm(bottom + 1 - top, 500), 19.9, 20.1);
    }

    [Fact]
    public void Experiment_23_levels_follow_the_power_as_the_driver_scales_them()
    {
        Experiment e = GrayRampExperiment.Create();
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["power"] = new double[] { 100 } };
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0, overrides).Bytes);

        Assert.Equal(100, job.Pens[0].PowerPercent);
        List<SortedSet<byte>> bands = BandLevels(job);
        // The driver's top level for power 100 is (100 x 199 + 50) / 100 = 199.
        for (int i = 1; i < 10; i++) Assert.Equal([(byte)(11 * i * 199 / 100)], bands[i]);
    }

    [Fact]
    public void Experiment_23_waits_for_Chris_and_says_what_is_guessed()
    {
        Experiment e = ExperimentCatalog.Get(23);
        Assert.True(e.OnlyWhenChrisAsks);
        Assert.Equal(ExperimentGroup.OnlyWhenChrisAsks, e.Group);
        Assert.Empty(DadText.Problems(e));
        Assert.DoesNotContain("\u2014", string.Join(" ", e.Steps.SelectMany(s => s.SetUp.Concat(s.WatchFor)).Append(e.ForChris)));

        string first = e.Steps[0].SetUp[0];
        Assert.Contains("Chris", first);
        Assert.Contains("old PC", first);
        Assert.StartsWith("Wait", first);

        Assert.Contains("0, 11, 22, 33, 44, 55, 66, 77, 88, 99", e.ForChris);
        Assert.Contains("white = 0 is a guess", e.ForChris);
        Assert.Contains("inverted", e.ForChris);
        Assert.Contains("ESC %D", e.ForChris);
    }

    [Fact]
    public void Experiment_23_defaults_stay_within_limits()
    {
        Experiment e = GrayRampExperiment.Create();
        Assert.Equal([50.0], e.Parameters.Single(p => p.Name == "power").Default);
        Assert.Equal([20.0], e.Parameters.Single(p => p.Name == "speed").Default);
        Assert.All(e.Parameters.Where(p => p.Unit == ParameterUnit.Speed), p => Assert.True(p.Max <= 90));
        Assert.Empty(JobLimitCheck.Warnings(BuildStep(e, 0), new ExperimentLimits()));
        Assert.Equal("E23S1Ramp", JobDecoder.Decode(BuildStep(e, 0).Bytes).Name);
    }
}
