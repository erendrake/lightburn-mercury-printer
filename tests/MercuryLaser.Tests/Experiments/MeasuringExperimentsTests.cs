using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

public class MeasuringExperimentsTests
{
    private static readonly int XOffset = MercuryMachine.XOffset(500);

    private static double Mm(int pixels) => pixels * 25.4 / 500;

    private static LaserJob BuildStep(Experiment experiment, int step, Dictionary<string, IReadOnlyList<double>>? overrides = null)
    {
        ExperimentValues values = new(experiment, overrides ?? new Dictionary<string, IReadOnlyList<double>>());
        return experiment.Steps[step].Build!(new ExperimentContext(new LaserSettings(), values));
    }

    private static DecodedJob Decode(Experiment experiment, int step) => JobDecoder.Decode(BuildStep(experiment, step).Bytes);

    private static void AssertFrontLeft(double left, double bottom, double right, double top)
    {
        Assert.InRange(left, 29, 31);
        Assert.InRange(bottom, 389, 391);
        Assert.InRange(right, left, 597);
        Assert.InRange(top, 0, bottom);
    }

    [Fact]
    public void Experiment_4_step_1_has_no_fill_and_step_2_fills_first()
    {
        Experiment e = OutlinePowerExperiment.Create();
        DecodedJob one = Decode(e, 0);
        Assert.Empty(one.Rows);
        Assert.DoesNotContain("ESC%A", one.CommandText);
        Assert.Equal(5, one.Cuts.Select(c => c.Pen).Distinct().Count());

        DecodedJob two = Decode(e, 1);
        Assert.NotEmpty(two.RowsFor(6));
        Assert.NotEmpty(two.Cuts);
        Assert.Equal(30, two.Pens[5].PowerPercent);
        Assert.Equal(500, two.Pens[5].SpeedTenths);
        Assert.Empty(two.RowsFor(1));
        Assert.Equal(6, two.Rows.Select(r => r.Pen).Distinct().Single());
    }

    [Fact]
    public void Experiment_4_lines_rise_in_power_left_to_right()
    {
        DecodedJob job = Decode(OutlinePowerExperiment.Create(), 0);
        int[] powers = [10, 25, 40, 55, 70];
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(powers[i], job.Pens[i].PowerPercent);
            Assert.Equal(100, job.Pens[i].SpeedTenths);
        }
        for (int pen = 1; pen < 5; pen++)
        {
            Assert.True(job.CutPoints(pen).Max(p => p.X) < job.CutPoints(pen + 1).Min(p => p.X));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Experiment_4_sits_front_left(int step)
    {
        DecodedJob job = Decode(OutlinePowerExperiment.Create(), step);
        List<PixelPoint> all = job.Cuts.SelectMany(c => job.CutPoints(c.Pen)).ToList();
        double left = Mm(all.Min(p => p.X) - XOffset);
        if (step == 1) left = Mm(job.EngravedBounds(6).Left - XOffset);
        // Step 1 leaves room at the left for the fill mark, so its first square starts 15 mm in.
        if (step == 0) Assert.InRange(left, 44, 46);
        AssertFrontLeft(step == 0 ? 30 : left, Mm(all.Max(p => p.Y)), Mm(all.Max(p => p.X) - XOffset), Mm(all.Min(p => p.Y)));
    }

    [Fact]
    public void Experiment_5_crosses_sit_10_mm_in_from_the_table_corners()
    {
        Experiment e = MeasuringSheetExperiment.Create();
        DecodedJob job = Decode(e, 0);
        List<PixelPoint> all = job.CutPoints(1);
        (double X, double Y)[] points = all.Select(p => (Mm(p.X - XOffset), Mm(p.Y))).ToArray();

        (double X, double Y)[] corners = [(10, 10), (587, 10), (10, 400), (587, 400)];
        foreach ((double cx, double cy) in corners)
        {
            (double X, double Y)[] near = points.Where(p => Math.Abs(p.X - cx) <= 6 && Math.Abs(p.Y - cy) <= 6).ToArray();
            Assert.NotEmpty(near);
            Assert.InRange((near.Min(p => p.X) + near.Max(p => p.X)) / 2, cx - 1, cx + 1);
            Assert.InRange((near.Min(p => p.Y) + near.Max(p => p.Y)) / 2, cy - 1, cy + 1);
            Assert.InRange(near.Max(p => p.X) - near.Min(p => p.X), 9, 11);
            Assert.InRange(near.Max(p => p.Y) - near.Min(p => p.Y), 9, 11);
        }
        Assert.InRange(points.Max(p => p.X), 586, 598);
        Assert.InRange(points.Max(p => p.Y), 399, 411);
        Assert.Empty(job.Rows);
    }

    [Fact]
    public void Experiment_5_has_the_rule_ticks_circle_and_square()
    {
        DecodedJob job = Decode(MeasuringSheetExperiment.Create(), 0);
        (double X, double Y)[] points = job.CutPoints(1).Select(p => (Mm(p.X - XOffset), Mm(p.Y))).ToArray();

        (double X, double Y)[] rule = points.Where(p => Math.Abs(p.Y - 380) <= 1).ToArray();
        Assert.InRange(rule.Max(p => p.X) - rule.Min(p => p.X), 499, 501);
        foreach (double x in new double[] { 30, 130, 230, 330, 430, 530 })
        {
            Assert.Contains(points, p => Math.Abs(p.X - x) <= 1 && Math.Abs(p.Y - 375) <= 1);
        }

        (double X, double Y)[] circle = points.Where(p => p.X is > 45 and < 155 && p.Y is > 260 and < 370).ToArray();
        Assert.InRange(circle.Max(p => p.X) - circle.Min(p => p.X), 99, 101);
        Assert.InRange(circle.Max(p => p.Y) - circle.Min(p => p.Y), 99, 101);

        (double X, double Y)[] square = points.Where(p => p.X is > 195 and < 305 && p.Y is > 260 and < 370).ToArray();
        Assert.InRange(square.Max(p => p.X) - square.Min(p => p.X), 99, 101);
        Assert.InRange(square.Max(p => p.Y) - square.Min(p => p.Y), 99, 101);
    }

    [Fact]
    public void Experiment_5_measuring_steps_send_nothing()
    {
        Experiment e = MeasuringSheetExperiment.Create();
        Assert.Equal(5, e.Steps.Count);
        Assert.NotNull(e.Steps[0].Build);
        Assert.All(e.Steps.Skip(1), s => Assert.Null(s.Build));
        Assert.Contains("141.4", string.Join(" ", e.Steps[4].WatchFor));
        Assert.Contains("tell Chris", string.Join(" ", e.Steps[0].IfSomethingGoesWrong!));
    }

    [Fact]
    public void Experiment_5_shapes_sit_on_the_front_strip_behind_the_rule()
    {
        DecodedJob job = Decode(MeasuringSheetExperiment.Create(), 0);
        (double X, double Y)[] points = job.CutPoints(1).Select(p => (Mm(p.X - XOffset), Mm(p.Y))).ToArray();
        (double X, double Y)[] shapes = points.Where(p => p.Y is > 255 and < 370 && p.X is > 40 and < 310).ToArray();
        Assert.InRange(shapes.Min(p => p.Y), 260, 270);
        Assert.InRange(shapes.Max(p => p.Y), 360, 370);
        Assert.All(points.Where(p => p.X is > 20 and < 540 && p.Y > 250), p => Assert.InRange(p.Y, 260, 410));
        string setUp = string.Join(" ", MeasuringSheetExperiment.Create().Steps[0].SetUp);
        Assert.Contains("560 mm (22 inches)", setUp);
        Assert.Contains("180 mm (7 inches)", setUp);
        Assert.Contains("you do not need a separate piece there", setUp);

        // The strip at its inch size: 22 x 7 inches from the front left corner of the table.
        double stripRight = 22 * 25.4, stripTop = 410 - 7 * 25.4;
        List<(double X, double Y)[]> marks = job.Cuts.Select(c => c.Pen).Distinct().Select(pen => job.CutPoints(pen).Select(p => (Mm(p.X - XOffset), Mm(p.Y))).ToArray()).ToList();
        (double X, double Y)[] all = marks.SelectMany(m => m).ToArray();
        (double X, double Y)[] frontLeft = all.Where(p => p.X < 560 && p.Y > 230).ToArray();
        Assert.All(frontLeft, p => { Assert.InRange(p.X, 0, stripRight); Assert.InRange(p.Y, stripTop, 410); });
        // The front left cross is among them; the other three crosses are not.
        Assert.Contains(frontLeft, p => Math.Abs(p.X - 10) <= 6 && Math.Abs(p.Y - 400) <= 6);
        Assert.DoesNotContain(frontLeft, p => p.X > 570);
        Assert.All(all.Where(p => p.X > stripRight || p.Y < stripTop), p => Assert.True(p.Y < 230 || p.X > 560));
    }

    [Fact]
    public void Experiment_5_says_the_expected_cross_distances()
    {
        Experiment e = MeasuringSheetExperiment.Create();
        string watch = string.Join(" ", e.Steps[1].WatchFor);
        Assert.Contains("10 mm from the left edge", watch);
        Assert.Contains("587 mm", watch);
        Assert.Contains("the ones at the back 400 mm", watch);
        Assert.Contains("587", e.Steps[1].ForChris);
        Assert.Contains("400", e.Steps[1].ForChris);
    }

    [Fact]
    public void Experiment_6_text_stays_true_when_passes_change()
    {
        Experiment e = PassesExperiment.Create();
        string text = (e.Title + e.Steps[0].Title + string.Join(" ", e.Steps[0].SetUp) + string.Join(" ", e.Steps[0].WatchFor)).ToLowerInvariant();
        foreach (string word in new[] { "once", "twice", "three", "two", "one more", "more and more", "1", "2", "3" })
        {
            Assert.DoesNotContain(word, text);
        }
        Assert.Contains("1, 2, 3", e.Steps[0].ForChris);
    }

    [Fact]
    public void Experiment_5_accepts_a_full_bed_after_a_settings_save_rounding()
    {
        Experiment e = MeasuringSheetExperiment.Create();
        LaserSettings rounded = new() { WorkspaceWidthMm = 596.9, WorkspaceHeightMm = 409.956 };
        DecodedJob job = JobDecoder.Decode(e.Steps[0].Build!(new ExperimentContext(rounded, ExperimentValues.Defaults(e))).Bytes);
        Assert.NotEmpty(job.Cuts);
    }

    [Fact]
    public void Experiment_7_steps_reuse_nothing_and_say_how_to_mark_pieces()
    {
        Experiment e = AirExperiment.Create();
        Assert.Contains("the squares with the air off and the squares with the air on", e.Steps[4].SetUp[0]);
        Assert.Equal("If you skipped the last step, skip this one too.", e.Steps[5].SetUp[0]);
        for (int i = 1; i <= 5; i++)
        {
            Assert.Contains("pencil", string.Join(" ", e.Steps[i].SetUp));
            Assert.Contains("clean part", string.Join(" ", e.Steps[i].SetUp));
        }
        Assert.Contains("new piece", e.Steps[2].Material);
        Assert.Contains("new piece", e.Steps[5].Material);
        Assert.Equal(40, e.Parameters.Single(p => p.Name == "linePower").Max);
        string watch = string.Join(" ", e.Steps[1].WatchFor);
        Assert.Contains("Does the needle dip?", watch);
        Assert.Contains("keep a hand on the compressor", watch);
        Assert.All(new[] { 2, 3, 5 }, i => Assert.EndsWith(".", e.Steps[i].Material));
    }

    [Fact]
    public void Experiment_5_refuses_when_the_settings_bed_is_smaller_than_the_table()
    {
        Experiment e = MeasuringSheetExperiment.Create();
        ExperimentValues values = ExperimentValues.Defaults(e);
        LaserSettings small = new() { WorkspaceWidthMm = 500, WorkspaceHeightMm = 300 };
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => e.Steps[0].Build!(new ExperimentContext(small, values)));
        Assert.Equal("This sheet needs the whole table (597 x 410 mm). The bed size in Settings is smaller. Tell Chris.", error.Message);
    }

    [Fact]
    public void Experiment_6_repeats_rows_for_passes()
    {
        Experiment e = PassesExperiment.Create();
        DecodedJob job = Decode(e, 0);
        int one = job.RowsFor(1).Count();
        Assert.True(one > 0);
        Assert.Equal(2 * one, job.RowsFor(2).Count());
        Assert.Equal(3 * one, job.RowsFor(3).Count());
        List<(int Left, int Top, int Right, int Bottom)> boxes = Enumerable.Range(1, 3).Select(job.EngravedBounds).ToList();
        AssertFrontLeft(Mm(boxes.Min(b => b.Left) - XOffset), Mm(boxes.Max(b => b.Bottom) + 1),
                        Mm(boxes.Max(b => b.Right) - XOffset), Mm(boxes.Min(b => b.Top)));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 65535)]
    [InlineData(3, 65533)]
    public void Experiment_7_air_masks(int stepIndex, int mask)
    {
        Experiment e = AirExperiment.Create();
        // Steps are numbered from 1 in dad's text: 2 is air off, 3 is air on, 4 is one square only.
        DecodedJob job = Decode(e, stepIndex);
        Assert.Equal(mask, job.AirMask);
        Assert.NotEmpty(job.Rows);
        Assert.Empty(job.Cuts);
        List<(int Left, int Top, int Right, int Bottom)> boxes = job.Rows.Select(r => r.Pen).Distinct().Select(job.EngravedBounds).ToList();
        AssertFrontLeft(Mm(boxes.Min(b => b.Left) - XOffset), Mm(boxes.Max(b => b.Bottom) + 1),
                        Mm(boxes.Max(b => b.Right) - XOffset), Mm(boxes.Min(b => b.Top)));
    }

    [Fact]
    public void Experiment_7_step_4_has_two_squares()
    {
        DecodedJob job = Decode(AirExperiment.Create(), 3);
        Assert.Equal(2, job.Rows.Select(r => r.Pen).Distinct().Count());
        Assert.Equal(65533, job.AirMask);
    }

    [Fact]
    public void Experiment_7_step_1_sends_nothing()
    {
        Experiment e = AirExperiment.Create();
        Assert.Null(e.Steps[0].Build);
        Assert.Contains("gauge", string.Join(" ", e.Steps[0].SetUp));
        Assert.Contains("hand", string.Join(" ", e.Steps[0].SetUp));
    }

    [Fact]
    public void Experiment_7_outlines_are_separate_jobs_with_air_off_then_on()
    {
        Experiment e = AirExperiment.Create();
        Assert.Equal(6, e.Steps.Count);
        DecodedJob off = Decode(e, 4);
        DecodedJob on = Decode(e, 5);
        Assert.Equal(0, off.AirMask);
        Assert.Equal(65535, on.AirMask);
        Assert.Empty(off.Rows);
        Assert.NotEmpty(off.Cuts);
        Assert.Equal(15, off.Pens[0].PowerPercent);
        Assert.Equal(100, off.Pens[0].SpeedTenths);
        Assert.Contains("skip", e.Steps[4].SetUp[0]);
        Assert.Contains("same", string.Join(" ", e.Steps[4].WatchFor));
        List<PixelPoint> points = off.CutPoints(1);
        AssertFrontLeft(Mm(points.Min(p => p.X) - XOffset), Mm(points.Max(p => p.Y)),
                        Mm(points.Max(p => p.X) - XOffset), Mm(points.Min(p => p.Y)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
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
}
