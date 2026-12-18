using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

public class MeasuringExperiments2Tests
{
    private static LaserJob BuildStep(Experiment experiment, int step, Dictionary<string, IReadOnlyList<double>>? overrides = null)
    {
        ExperimentValues values = new(experiment, overrides ?? new Dictionary<string, IReadOnlyList<double>>());
        return experiment.Steps[step].Build!(new ExperimentContext(new LaserSettings(), values));
    }

    private static double Mm(int pixels, int dpi) => pixels * 25.4 / dpi;

    private static void AssertBox(double left, double bottom, double right, double top)
    {
        Assert.InRange(left, 29, 31);
        Assert.InRange(bottom, 389, 391);
        Assert.InRange(right, left, 597);
        Assert.InRange(top, 0, bottom);
    }

    private static void AssertCutBox(DecodedJob job, IEnumerable<int> pens, int dpi = 500)
    {
        int xOffset = MercuryMachine.XOffset(dpi);
        List<PixelPoint> points = pens.SelectMany(job.CutPoints).ToList();
        AssertBox(Mm(points.Min(p => p.X) - xOffset, dpi), Mm(points.Max(p => p.Y), dpi),
                  Mm(points.Max(p => p.X) - xOffset, dpi), Mm(points.Min(p => p.Y), dpi));
    }

    [Theory]
    [InlineData(0, 250)]
    [InlineData(1, 500)]
    [InlineData(2, 1000)]
    public void Experiment_8_steps_run_at_their_dpi(int step, int dpi)
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(ResolutionExperiment.Create(), step).Bytes);
        Assert.Contains($"ESC*t{dpi}R", job.Commands);
        Assert.NotEmpty(job.RowsFor(1));
        Assert.Empty(job.Cuts);
    }

    [Theory]
    [InlineData(0, 250)]
    [InlineData(1, 500)]
    [InlineData(2, 1000)]
    public void Experiment_8_has_a_square_and_five_bar_pairs_front_left(int step, int dpi)
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(ResolutionExperiment.Create(), step).Bytes);
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);
        int xOffset = MercuryMachine.XOffset(dpi);
        AssertBox(Mm(left - xOffset, dpi), Mm(bottom + 1, dpi), Mm(right - xOffset, dpi), Mm(top, dpi));
        Assert.InRange(Mm(bottom - top + 1, dpi), 14.5, 15.5);
    }

    [Fact]
    public void Experiment_8_wants_one_resolution_per_step()
    {
        ExperimentParameter dpis = ResolutionExperiment.Create().Parameters.Single(p => p.Name == "dpis");
        Assert.Equal(3, dpis.MinCount);
        Assert.Equal(3, dpis.MaxCount);
        Assert.Equal(new double[] { 250, 500, 1000 }, dpis.Default);
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["dpis"] = new double[] { 200, 300, 600 } };
        Assert.Contains("ESC*t600R", JobDecoder.Decode(BuildStep(ResolutionExperiment.Create(), 2, overrides).Bytes).Commands);
    }

    [Fact]
    public void Experiment_8_dad_text_says_coarse_medium_fine()
    {
        Experiment e = ResolutionExperiment.Create();
        string text = string.Join(" ", e.Steps.Select(s => s.Title));
        Assert.Contains("oarse", text);
        Assert.Contains("edium", text);
        Assert.Contains("ine", text);
    }

    [Fact]
    public void Experiment_9_speeds_fall_left_to_right_at_full_power()
    {
        Experiment e = CuttingThroughExperiment.Create();
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0).Bytes);
        int[] tenths = [30, 20, 15, 10, 8];
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(100, job.Pens[i].PowerPercent);
            Assert.Equal(tenths[i], job.Pens[i].SpeedTenths);
            Assert.NotEmpty(job.CutsFor(i + 1));
        }
        Assert.Empty(job.Rows);
        for (int i = 1; i < 5; i++)
        {
            Assert.True(job.CutPoints(i).Max(p => p.X) < job.CutPoints(i + 1).Min(p => p.X));
        }
        Assert.Equal(5, e.Parameters.Single(p => p.Name == "speeds").Default.Count);
    }

    [Fact]
    public void Experiment_9_squares_sit_front_left()
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(CuttingThroughExperiment.Create(), 0).Bytes);
        AssertCutBox(job, Enumerable.Range(1, 5));
        List<PixelPoint> first = job.CutPoints(1);
        Assert.InRange(Mm(first.Max(p => p.X) - first.Min(p => p.X), 500), 24.5, 25.5);
    }

    [Fact]
    public void Experiment_9_refuses_more_than_16_squares()
    {
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["speeds"] = Enumerable.Repeat(2.0, 17).ToArray() };
        ExperimentParameter speeds = CuttingThroughExperiment.Create().Parameters.Single(p => p.Name == "speeds");
        Assert.True(speeds.MaxCount <= 16);
        Assert.Throws<InvalidOperationException>(() => BuildStep(CuttingThroughExperiment.Create(), 0, overrides));
    }

    [Fact]
    public void Experiment_10_cuts_the_inner_square_before_the_outer()
    {
        Experiment e = CutWidthExperiment.Create();
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0).Bytes);
        Assert.Empty(job.Rows);
        List<PixelPoint> inner = job.CutPoints(1);
        List<PixelPoint> outer = job.CutPoints(2);
        Assert.InRange(Mm(inner.Max(p => p.X) - inner.Min(p => p.X), 500), 49.5, 50.5);
        Assert.InRange(Mm(outer.Max(p => p.X) - outer.Min(p => p.X), 500), 69.5, 70.5);
        Assert.True(job.Cuts.Where(c => c.Pen == 1).Max(c => job.Cuts.IndexOf(c)) < job.Cuts.Where(c => c.Pen == 2).Min(c => job.Cuts.IndexOf(c)));
        Assert.Equal(100, job.Pens[0].PowerPercent);
        Assert.Equal(15, job.Pens[0].SpeedTenths);
        Assert.Equal(job.Pens[0].SpeedTenths, job.Pens[1].SpeedTenths);
        AssertCutBox(job, [1, 2]);
    }

    [Fact]
    public void Experiment_11_both_steps_send_the_same_bytes()
    {
        Experiment e = SameSpotTwiceExperiment.Create();
        Assert.Equal(2, e.Steps.Count);
        Assert.Equal(BuildStep(e, 0).Bytes, BuildStep(e, 1).Bytes);
        Assert.Contains("Click Yes.", string.Join(" ", e.Steps[1].SetUp));
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0).Bytes);
        Assert.Empty(job.Rows);
        Assert.NotEmpty(job.Cuts);
        AssertCutBox(job, [1]);
    }

    [Fact]
    public void Experiment_12_second_star_has_many_short_lines()
    {
        Experiment e = CornersExperiment.Create();
        Assert.Equal(2, e.Steps.Count);
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0).Bytes);
        Assert.Equal(10, job.CutsFor(1).Count());
        // Each of the 10 edges is 21.79 mm long and is cut as 22 pieces of about 0.99 mm: 220 in all.
        Assert.Equal(220, job.CutsFor(2).Count());
        double longest = job.CutsFor(2).Max(c => Math.Sqrt(Math.Pow(c.To.X - c.From.X, 2) + Math.Pow(c.To.Y - c.From.Y, 2)));
        Assert.InRange(Mm((int)Math.Round(longest), 500), 0.8, 1.2);
        Assert.Empty(job.Rows);
        AssertCutBox(job, [1, 2]);
    }

    [Fact]
    public void Experiment_12_panel_steps_come_from_one_constant()
    {
        Experiment e = CornersExperiment.Create();
        Assert.Contains(CornersExperiment.PanelRampSteps, e.Steps[0].SetUp);
        Assert.Contains(CornersExperiment.PanelRampSteps, e.Steps[1].SetUp);
        Assert.Contains("fill in the menu path", e.ForChris);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    public void Dad_text_is_plain_and_defaults_stay_within_limits(int number)
    {
        Experiment e = ExperimentCatalog.Get(number);
        Assert.Empty(DadText.Problems(e));
        foreach (ExperimentParameter p in e.Parameters)
        {
            double max = p.Unit == ParameterUnit.Speed ? 90 : p.Unit == ParameterUnit.Power ? 100 : double.MaxValue;
            Assert.All(p.Default, v => Assert.InRange(v, p.Min, Math.Min(p.Max, max)));
            if (p.Unit == ParameterUnit.Speed) Assert.True(p.Max <= 90);
            Assert.InRange(p.Default.Count, p.MinCount, p.MaxCount);
        }
    }

    [Fact]
    public void Experiments_9_and_10_start_with_staying_at_the_laser_and_name_the_fire_placeholder()
    {
        foreach (Experiment e in new[] { CuttingThroughExperiment.Create(), CutWidthExperiment.Create() })
        {
            Assert.True(e.OnlyWhenChrisAsks, $"Experiment {e.Number} stays Chris-only until FireResponse is written");
            Assert.Equal(ChrisAsksText.OnlyWhenAsked, e.Steps[0].SetUp[0]);
            Assert.Equal(CuttingThroughExperiment.SafetyLine, e.Steps[0].SetUp[1]);
            Assert.Contains(CuttingThroughExperiment.FireResponse, string.Join(" ", e.Steps[0].IfSomethingGoesWrong!));
            Assert.Contains("FireResponse", e.ForChris);
            Assert.All(e.Parameters.Where(p => p.Unit == ParameterUnit.Speed), p => Assert.Equal(0.5, p.Min));
        }
        Assert.Contains("experiment 9", string.Join(" ", CutWidthExperiment.Create().Steps[0].SetUp));
    }

    [Fact]
    public void Experiment_11_reads_in_the_order_dad_acts()
    {
        Experiment e = SameSpotTwiceExperiment.Create();
        IReadOnlyList<string> second = e.Steps[1].SetUp;
        Assert.Equal(2, second.Count);
        Assert.StartsWith("When you click Send, the window will ask", second[1]);
        Assert.Contains("Click Yes", second[1]);
        Assert.EndsWith("Do not touch the cardboard. Go to the next step.", e.Steps[0].WatchFor[^1]);
    }

    [Fact]
    public void Experiments_8_and_12_use_a_new_marked_piece_for_each_step()
    {
        foreach (Experiment e in new[] { ResolutionExperiment.Create(), CornersExperiment.Create() })
        {
            for (int i = 0; i < e.Steps.Count; i++)
            {
                string setUp = string.Join(" ", e.Steps[i].SetUp);
                Assert.Contains($"write \"{i + 1}\"", setUp);
                Assert.Equal(i > 0, setUp.Contains("new piece"));
            }
        }
    }
}
