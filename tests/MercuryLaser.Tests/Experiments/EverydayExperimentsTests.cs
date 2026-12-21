using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

public class EverydayExperimentsTests
{
    private static LaserJob BuildStep(Experiment experiment, int step, Dictionary<string, IReadOnlyList<double>>? overrides = null)
    {
        ExperimentValues values = new(experiment, overrides ?? new Dictionary<string, IReadOnlyList<double>>());
        return experiment.Steps[step].Build!(new ExperimentContext(new LaserSettings(), values));
    }

    [Fact]
    public void Experiment_1_has_fill_and_outline_squares_and_a_border()
    {
        Experiment e = MaterialSettingsExperiment.Create();
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0).Bytes);

        for (int pen = 1; pen <= 6; pen++)
        {
            Assert.NotEmpty(job.RowsFor(pen));
            Assert.Empty(job.CutsFor(pen));
        }
        for (int pen = 7; pen <= 13; pen++)
        {
            Assert.Empty(job.RowsFor(pen));
            Assert.NotEmpty(job.CutsFor(pen));
        }
        Assert.Equal(20, job.Pens[0].PowerPercent);
        Assert.Equal(500, job.Pens[0].SpeedTenths);
        Assert.Equal(40, job.Pens[1].PowerPercent);
        Assert.Equal(300, job.Pens[3].SpeedTenths);
        Assert.Equal(10, job.Pens[6].PowerPercent);
        Assert.Equal(100, job.Pens[12].PowerPercent);
        Assert.Equal(20, job.Pens[12].SpeedTenths);
        Assert.Empty(job.RowsFor(14));
    }

    [Fact]
    public void Experiment_1_refuses_more_than_16_settings()
    {
        Experiment e = MaterialSettingsExperiment.Create();
        Dictionary<string, IReadOnlyList<double>> overrides = new()
        {
            ["fillPowers"] = new double[] { 5, 10, 15, 20, 25, 30, 35, 40, 45, 50 },
        };
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => BuildStep(e, 0, overrides));
        Assert.Equal("That makes 26 squares, and the laser holds 16 settings in one job, one of them for the border. Use fewer powers or speeds.", error.Message);
    }

    [Fact]
    public void Experiment_1_accepts_exactly_15_squares()
    {
        Experiment e = MaterialSettingsExperiment.Create();
        Dictionary<string, IReadOnlyList<double>> overrides = new()
        {
            ["fillPowers"] = new double[] { 10, 20, 30, 40, 50 },
            ["fillSpeeds"] = new double[] { 50, 30 },
            ["outlinePowers"] = new double[] { 10, 20, 30, 40, 50 },
            ["outlineSpeeds"] = new double[] { 5 },
        };
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0, overrides).Bytes);
        Assert.NotEmpty(job.CutsFor(16));
    }

    [Fact]
    public void Experiment_2_is_15_fill_squares_powers_1_to_15()
    {
        Experiment e = FaintestMarkExperiment.Create();
        Assert.Equal(2, e.Steps.Count);
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0).Bytes);

        for (int i = 0; i < 15; i++)
        {
            Assert.Equal(i + 1, job.Pens[i].PowerPercent);
            Assert.Equal(500, job.Pens[i].SpeedTenths);
            Assert.NotEmpty(job.RowsFor(i + 1));
        }
        Assert.Empty(job.Cuts);
        // Square 1 is the leftmost.
        Assert.True(job.EngravedBounds(1).Left < job.EngravedBounds(2).Left);
        Assert.True(job.EngravedBounds(14).Right < job.EngravedBounds(15).Left);
        Assert.NotEqual(e.Steps[0].Material, e.Steps[1].Material);
        Assert.Equal(job.Commands.Count, JobDecoder.Decode(BuildStep(e, 1).Bytes).Commands.Count);
    }

    [Fact]
    public void Experiment_2_squares_are_10_mm()
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(FaintestMarkExperiment.Create(), 0).Bytes);
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);
        Assert.InRange(right - left + 1, 196, 199);
        Assert.InRange(bottom - top + 1, 196, 199);
    }

    [Fact]
    public void Experiment_3_steps_2_and_3_are_line_work_at_power_0_only()
    {
        Experiment e = ShowWhereExperiment.Create();
        Assert.Equal(3, e.Steps.Count);
        foreach (int step in new[] { 1, 2 })
        {
            DecodedJob job = JobDecoder.Decode(BuildStep(e, step).Bytes);
            Assert.Empty(job.Rows);
            Assert.NotEmpty(job.Cuts);
            Assert.Equal(0, job.Pens[0].PowerPercent);
            Assert.All(job.Cuts, c => Assert.Equal(1, c.Pen));
        }
    }

    [Fact]
    public void Experiment_3_puts_a_dark_line_in_the_same_setting_just_before_the_power_0_one()
    {
        Experiment e = ShowWhereExperiment.Create();
        DecodedJob dark = JobDecoder.Decode(BuildStep(e, 0).Bytes), zero = JobDecoder.Decode(BuildStep(e, 1).Bytes);
        Assert.Equal(new PenSetting(100, 40), dark.Pens[0]);
        Assert.Equal(new PenSetting(100, 0), zero.Pens[0]);
        Assert.All(dark.Cuts.Concat(zero.Cuts), c => Assert.Equal(1, c.Pen));

        // Side by side, not touching, so a mark from step 2 cannot be mistaken for step 1's.
        Assert.True(zero.CutPoints(1).Max(p => p.X) < dark.CutPoints(1).Min(p => p.X));
        Assert.Contains(ChrisAsksText.Restart, e.Steps[0].SetUp);
        Assert.Contains("Do not switch the laser off", string.Join(" ", e.Steps[1].SetUp));
    }

    [Fact]
    public void Experiment_3_too_big_for_the_table_is_a_plain_message()
    {
        Experiment e = ShowWhereExperiment.Create();
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["widthMm"] = new double[] { 900 } };
        Assert.Throws<InvalidOperationException>(() => BuildStep(e, 2, overrides));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Dad_text_is_plain_and_defaults_stay_within_limits(int number)
    {
        Experiment e = ExperimentCatalog.Get(number);
        Assert.Empty(DadText.Problems(e));
        foreach (ExperimentParameter p in e.Parameters)
        {
            double max = p.Unit == ParameterUnit.Speed ? 90 : p.Unit == ParameterUnit.Power ? 100 : double.MaxValue;
            Assert.All(p.Default, v => Assert.InRange(v, p.Min, Math.Min(p.Max, max)));
            if (p.Unit == ParameterUnit.Speed) Assert.True(p.Max <= 90);
        }
    }

    private static readonly int XOffset = MercuryMachine.XOffset(500);

    private static double Mm(int pixels) => pixels * 25.4 / 500;

    private static void AssertBox(double left, double bottom, double right, double top)
    {
        Assert.InRange(left, 29, 31);
        Assert.InRange(bottom, 389, 391);
        Assert.InRange(right, left, 597);
        Assert.InRange(top, 0, bottom);
    }

    [Fact]
    public void Experiment_1_border_sits_front_left()
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(MaterialSettingsExperiment.Create(), 0).Bytes);
        List<PixelPoint> border = job.CutPoints(13);
        AssertBox(Mm(border.Min(p => p.X) - XOffset), Mm(border.Max(p => p.Y)),
                  Mm(border.Max(p => p.X) - XOffset), Mm(border.Min(p => p.Y)));
    }

    [Fact]
    public void Experiment_2_row_sits_front_left()
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(FaintestMarkExperiment.Create(), 0).Bytes);
        List<(int Left, int Top, int Right, int Bottom)> boxes = Enumerable.Range(1, 15).Select(job.EngravedBounds).ToList();
        AssertBox(Mm(boxes.Min(b => b.Left) - XOffset), Mm(boxes.Max(b => b.Bottom) + 1),
                  Mm(boxes.Max(b => b.Right) - XOffset), Mm(boxes.Min(b => b.Top)));
    }

    [Fact]
    public void Experiment_3_rectangle_sits_front_left()
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(ShowWhereExperiment.Create(), 2).Bytes);
        List<PixelPoint> points = job.CutPoints(1);
        AssertBox(Mm(points.Min(p => p.X) - XOffset), Mm(points.Max(p => p.Y)),
                  Mm(points.Max(p => p.X) - XOffset), Mm(points.Min(p => p.Y)));
    }

    [Fact]
    public void Experiment_3_never_burns_even_when_asked_to()
    {
        Experiment e = ShowWhereExperiment.Create();
        Assert.Equal(0, e.Parameters.Single(p => p.Name == "power").Max);
        ExperimentOverrides overrides = ExperimentOverrides.Parse("""{ "3": { "power": 30 } }""", [e]);
        Assert.NotEmpty(overrides.Problems);
        Assert.Equal(0, overrides.ValuesFor(e).One("power"));
    }

    [Fact]
    public void Experiment_3_only_goes_on_the_material_after_a_clean_test()
    {
        Experiment e = ShowWhereExperiment.Create();
        Assert.StartsWith("Only do this if step 2 left no mark.", e.Steps[2].SetUp[0]);
        Assert.Contains("Do not do step 3", string.Join(" ", e.Steps[1].IfSomethingGoesWrong!));
    }

    [Fact]
    public void Experiment_1_says_to_count_fill_and_outline_squares_separately() =>
        Assert.Contains("separately", string.Join(" ", MaterialSettingsExperiment.Create().Steps[0].WatchFor));

    [Fact]
    public void Experiment_1_says_the_border_may_set_the_piece_loose() =>
        Assert.Contains("set the piece loose", string.Join(" ", MaterialSettingsExperiment.Create().Steps[0].WatchFor));
}
