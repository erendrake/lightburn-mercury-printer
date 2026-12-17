using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

public class FillSettingsExperimentsTests
{
    private static readonly int XOffset = MercuryMachine.XOffset(500);

    private static LaserJob BuildStep(Experiment experiment, int step, Dictionary<string, IReadOnlyList<double>>? overrides = null)
    {
        ExperimentValues values = new(experiment, overrides ?? new Dictionary<string, IReadOnlyList<double>>());
        return experiment.Steps[step].Build!(new ExperimentContext(new LaserSettings(), values));
    }

    private static double Mm(int pixels) => pixels * 25.4 / 500;

    private static void AssertBox(double left, double bottom, double right, double top)
    {
        Assert.InRange(left, 29, 31);
        Assert.InRange(bottom, 389, 391);
        Assert.InRange(right, left, 597);
        Assert.InRange(top, 0, bottom);
    }

    private static void AssertEngravedBox(DecodedJob job, IEnumerable<int> pens)
    {
        List<(int Left, int Top, int Right, int Bottom)> boxes = pens.Select(job.EngravedBounds).ToList();
        AssertBox(Mm(boxes.Min(b => b.Left) - XOffset), Mm(boxes.Max(b => b.Bottom) + 1),
                  Mm(boxes.Max(b => b.Right) - XOffset), Mm(boxes.Min(b => b.Top)));
    }

    private static void AssertCutBox(DecodedJob job, IEnumerable<int> pens)
    {
        List<PixelPoint> points = pens.SelectMany(job.CutPoints).ToList();
        AssertBox(Mm(points.Min(p => p.X) - XOffset), Mm(points.Max(p => p.Y)),
                  Mm(points.Max(p => p.X) - XOffset), Mm(points.Min(p => p.Y)));
    }

    // ---- Experiment 13

    [Fact]
    public void Experiment_13_has_a_bar_per_speed_in_both_steps_front_left()
    {
        Experiment e = RowDirectionExperiment.Create();
        Assert.Equal(2, e.Steps.Count);
        for (int step = 0; step < 2; step++)
        {
            DecodedJob job = JobDecoder.Decode(BuildStep(e, step).Bytes);
            Assert.Equal(new[] { 900, 700, 500 }, job.Pens.Take(3).Select(p => p.SpeedTenths));
            Assert.All(job.Pens.Take(3), p => Assert.Equal(25, p.PowerPercent));
            Assert.Empty(job.Cuts);
            for (int pen = 1; pen <= 3; pen++)
            {
                (int left, int top, int right, int bottom) = job.EngravedBounds(pen);
                Assert.InRange(Mm(right - left + 1), 39.5, 40.5);
                Assert.InRange(Mm(bottom - top + 1), 2.5, 3.5);
            }
            AssertEngravedBox(job, [1, 2, 3]);
        }
    }

    [Fact]
    public void Experiment_13_step_2_rows_all_run_left_to_right()
    {
        Experiment e = RowDirectionExperiment.Create();
        DecodedJob both = JobDecoder.Decode(BuildStep(e, 0).Bytes);
        DecodedJob one = JobDecoder.Decode(BuildStep(e, 1).Bytes);

        Assert.Contains(both.Rows, r => !r.LeftToRight);
        Assert.All(one.Rows, r => Assert.True(r.LeftToRight));
        for (int pen = 1; pen <= 3; pen++)
        {
            Assert.True(both.BurnedPixels(pen).SetEquals(one.BurnedPixels(pen)));
        }
    }

    [Fact]
    public void Experiment_13_speeds_may_be_changed_and_stay_in_the_list_limits()
    {
        Experiment e = RowDirectionExperiment.Create();
        ExperimentParameter speeds = e.Parameters.Single(p => p.Name == "speeds");
        Assert.True(speeds.MaxCount <= 16);
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["speeds"] = new double[] { 80, 60 } };
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0, overrides).Bytes);
        Assert.NotEmpty(job.RowsFor(2));
        Assert.Empty(job.RowsFor(3));
    }

    // ---- Experiment 14

    [Fact]
    public void Experiment_14_angled_squares_are_line_work_only()
    {
        Experiment e = AngledFillExperiment.Create();
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0).Bytes);

        Assert.NotEmpty(job.RowsFor(1));
        for (int pen = 2; pen <= 5; pen++)
        {
            Assert.Empty(job.RowsFor(pen));
            Assert.NotEmpty(job.CutsFor(pen));
        }
        Assert.All(job.Pens.Take(5), p => Assert.Equal(25, p.PowerPercent));
        Assert.All(job.Pens.Take(5), p => Assert.Equal(500, p.SpeedTenths));
        Assert.Contains("line work", e.ForChris);
    }

    [Fact]
    public void Experiment_14_squares_are_20_mm_and_sit_front_left()
    {
        Experiment e = AngledFillExperiment.Create();
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0).Bytes);
        Assert.Equal("E14S1Angles", job.Name);
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);
        Assert.InRange(Mm(right - left + 1), 19.5, 20.5);
        Assert.InRange(Mm(bottom - top + 1), 19.5, 20.5);

        List<double> lefts = [Mm(left - XOffset)], rights = [Mm(right - XOffset)], tops = [Mm(top)], bottoms = [Mm(bottom + 1)];
        foreach (int pen in new[] { 2, 3, 4, 5 })
        {
            List<PixelPoint> points = job.CutPoints(pen);
            Assert.InRange(Mm(points.Max(p => p.X) - points.Min(p => p.X)), 19.5, 20.5);
            Assert.InRange(Mm(points.Max(p => p.Y) - points.Min(p => p.Y)), 19.5, 20.5);
            lefts.Add(Mm(points.Min(p => p.X) - XOffset));
            rights.Add(Mm(points.Max(p => p.X) - XOffset));
            tops.Add(Mm(points.Min(p => p.Y)));
            bottoms.Add(Mm(points.Max(p => p.Y)));
        }
        AssertBox(lefts.Min(), bottoms.Max(), rights.Max(), tops.Min());
        Assert.InRange(rights.Max() - lefts.Min(), 119, 121);                // five squares and four gaps
    }

    [Theory]
    [InlineData(0.1, 2)]
    [InlineData(0.05, 1)]
    [InlineData(0.2, 4)]
    public void Experiment_14_line_spacing_is_whole_pixels_for_0_and_90_degrees(double spacingMm, int pixels)
    {
        Experiment e = AngledFillExperiment.Create();
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["spacingMm"] = new double[] { spacingMm } };
        DecodedJob job = JobDecoder.Decode(BuildStep(e, 0, overrides).Bytes);

        Assert.Contains("ESC*t500R", job.Commands);
        List<int> ys = job.CutsFor(2).Select(c => c.From.Y).Concat(job.CutsFor(2).Select(c => c.To.Y)).Distinct().Order().ToList();
        List<int> xs = job.CutsFor(4).Select(c => c.From.X).Concat(job.CutsFor(4).Select(c => c.To.X)).Distinct().Order().ToList();
        Assert.Contains(pixels, ys.Zip(ys.Skip(1), (p, q) => q - p));
        Assert.All(ys.Zip(ys.Skip(1), (p, q) => q - p).Where(d => d != 0), d => Assert.InRange(d, pixels, pixels));
        Assert.All(xs.Zip(xs.Skip(1), (p, q) => q - p).Where(d => d != 0), d => Assert.InRange(d, pixels, pixels));
    }

    [Fact]
    public void Experiment_14_for_chris_states_the_pixel_spacing() =>
        Assert.Contains("2 pixels", AngledFillExperiment.Create().ForChris);

    [Fact]
    public void Experiment_14_cross_hatch_has_twice_the_lines_of_one_angle()
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(AngledFillExperiment.Create(), 0).Bytes);
        int zero = job.CutsFor(2).Count(c => c.From != c.To);
        int cross = job.CutsFor(5).Count(c => c.From != c.To);
        Assert.InRange(cross, zero * 2 - 4, zero * 2 + 4);
        Assert.Equal(job.CutsFor(2).Count(c => c.From != c.To), job.CutsFor(4).Count(c => c.From != c.To));
    }

    [Fact]
    public void Experiment_14_spacing_changes_the_line_count()
    {
        Experiment e = AngledFillExperiment.Create();
        Dictionary<string, IReadOnlyList<double>> wide = new() { ["spacingMm"] = new double[] { 0.2 } };
        int fine = JobDecoder.Decode(BuildStep(e, 0).Bytes).CutsFor(2).Count();
        int coarse = JobDecoder.Decode(BuildStep(e, 0, wide).Bytes).CutsFor(2).Count();
        Assert.True(fine > coarse * 3 / 2);
    }

    // ---- Experiment 15

    [Fact]
    public void Experiment_15_has_four_steps_with_shrinking_padding()
    {
        Experiment e = RunUpExperiment.Create();
        ExperimentParameter scales = e.Parameters.Single(p => p.Name == "scales");
        Assert.Equal(4, scales.MinCount);
        Assert.Equal(4, scales.MaxCount);
        Assert.Equal(4, e.Steps.Count);

        int speedTenths = PenSetting.FromPercent(90, 25).SpeedTenths;
        int[] expected = new[] { 1.0, 0.75, 0.5, 0.25 }.Select(s => MercuryMachine.RasterPadBytes(speedTenths, 500, s)).ToArray();
        Assert.Equal(expected.OrderByDescending(x => x), expected);
        Assert.Equal(expected.Distinct().Count(), expected.Length);

        List<int> pads = [];
        for (int step = 0; step < 4; step++)
        {
            DecodedJob job = JobDecoder.Decode(BuildStep(e, step).Bytes);
            DecodedRow row = job.Rows[0];
            pads.Add(Array.FindIndex(row.Pixels, b => b != 0));
            Assert.Empty(job.Cuts);
            AssertEngravedBox(job, [1]);
        }
        Assert.Equal(expected, pads);
    }

    [Fact]
    public void Experiment_15_every_step_burns_the_same_square()
    {
        Experiment e = RunUpExperiment.Create();
        HashSet<PixelPoint> first = JobDecoder.Decode(BuildStep(e, 0).Bytes).BurnedPixels(1);
        for (int step = 1; step < 4; step++)
        {
            Assert.True(first.SetEquals(JobDecoder.Decode(BuildStep(e, step).Bytes).BurnedPixels(1)));
        }
        Assert.Equal(900, JobDecoder.Decode(BuildStep(e, 0).Bytes).Pens[0].SpeedTenths);
    }

    [Fact]
    public void Experiment_15_for_chris_reports_real_byte_counts()
    {
        string text = RunUpExperiment.Create().ForChris;
        int speedTenths = PenSetting.FromPercent(90, 25).SpeedTenths;
        foreach (double scale in new[] { 1.0, 0.75, 0.5, 0.25 })
        {
            Assert.Contains($"{MercuryMachine.RasterPadBytes(speedTenths, 500, scale)}", text);
        }
        Assert.Contains("bytes", text);
    }

    // ---- Experiment 16

    [Fact]
    public void Experiment_16_step_3_sends_a_quarter_of_the_rows()
    {
        Experiment e = RowSpacingExperiment.Create();
        Assert.Equal(3, e.Steps.Count);
        int[] rows = Enumerable.Range(0, 3).Select(s => JobDecoder.Decode(BuildStep(e, s).Bytes).Rows.Count).ToArray();
        Assert.InRange(rows[1], rows[0] / 2 - 1, rows[0] / 2 + 1);
        Assert.InRange(rows[2], rows[0] / 4 - 1, rows[0] / 4 + 1);
        Assert.InRange(rows[0], 390, 410);                              // 20 mm at 500 DPI is about 394 rows
    }

    [Fact]
    public void Experiment_16_keeps_full_detail_along_each_row_and_sits_front_left()
    {
        Experiment e = RowSpacingExperiment.Create();
        for (int step = 0; step < 3; step++)
        {
            DecodedJob job = JobDecoder.Decode(BuildStep(e, step).Bytes);
            Assert.Contains("ESC*t500R", job.Commands);
            (int left, int top, int right, int bottom) = job.EngravedBounds(1);
            Assert.InRange(Mm(right - left + 1), 19.5, 20.5);
            Assert.InRange(Mm(bottom - top + 1), 19, 20.5);
            Assert.Equal(300, job.Pens[0].PowerPercent * 10);
            Assert.Equal(500, job.Pens[0].SpeedTenths);
        }
        AssertEngravedBox(JobDecoder.Decode(BuildStep(e, 0).Bytes), [1]);
    }

    [Fact]
    public void Experiment_16_refuses_a_step_other_than_1_2_or_4()
    {
        Experiment e = RowSpacingExperiment.Create();
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["steps"] = new double[] { 1, 3, 4 } };
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => BuildStep(e, 1, overrides));
        Assert.Contains("1, 2 or 4", ex.Message);
        ExperimentParameter steps = e.Parameters.Single(p => p.Name == "steps");
        Assert.Equal(3, steps.MinCount);
        Assert.Equal(3, steps.MaxCount);
    }

    // ---- Experiment 17

    [Fact]
    public void Experiment_17_both_steps_burn_the_same_pixels()
    {
        Experiment e = BottomUpExperiment.Create();
        Assert.Equal(2, e.Steps.Count);
        DecodedJob top = JobDecoder.Decode(BuildStep(e, 0).Bytes);
        DecodedJob bottom = JobDecoder.Decode(BuildStep(e, 1).Bytes);

        Assert.True(top.BurnedPixels(1).SetEquals(bottom.BurnedPixels(1)));
        Assert.Equal(top.Rows.Count, bottom.Rows.Count);
        Assert.True(top.Rows.First().Y < top.Rows.Last().Y);
        Assert.True(bottom.Rows.First().Y > bottom.Rows.Last().Y);
        AssertBackedOff(top);
        AssertBackedOff(bottom);
    }

    private static void AssertBackedOff(DecodedJob job)
    {
        (int left, int upper, int right, int lower) = job.EngravedBounds(1);
        Assert.InRange(Mm(left - XOffset), 29, 31);
        double bottomMm = Mm(lower + 1);
        Assert.True(bottomMm <= 360, $"bottom edge {bottomMm} mm");
        Assert.True(bottomMm + 25 + 10 <= 410);
        Assert.InRange(Mm(upper), 0, bottomMm);
    }

    [Fact]
    public void Experiment_17_square_is_25_mm_with_a_notch_that_is_not_symmetric()
    {
        DecodedJob job = JobDecoder.Decode(BuildStep(BottomUpExperiment.Create(), 0).Bytes);
        HashSet<PixelPoint> burned = job.BurnedPixels(1);
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);
        Assert.InRange(Mm(right - left + 1), 24.5, 25.5);
        Assert.InRange(Mm(bottom - top + 1), 24.5, 25.5);

        HashSet<PixelPoint> mirrored = burned.Select(p => new PixelPoint(left + right - p.X, p.Y)).ToHashSet();
        HashSet<PixelPoint> flipped = burned.Select(p => new PixelPoint(p.X, top + bottom - p.Y)).ToHashSet();
        Assert.False(burned.SetEquals(mirrored));
        Assert.False(burned.SetEquals(flipped));
        Assert.True(burned.Count < (right - left + 1) * (bottom - top + 1));   // there is a notch
    }

    // ---- All five

    public static IEnumerable<object[]> Numbers => [[13], [14], [15], [16], [17]];

    [Theory]
    [MemberData(nameof(Numbers))]
    public void Dad_text_is_plain_and_defaults_stay_within_limits(int number)
    {
        Experiment e = ExperimentCatalog.Get(number);
        Assert.Empty(DadText.Problems(e));
        Assert.DoesNotContain("\u2014", e.ForChris);
        foreach (ExperimentStep step in e.Steps)
        {
            string all = string.Join(" ", new[] { step.Title, step.Material }.Concat(step.SetUp).Concat(step.WatchFor).Concat(step.IfSomethingGoesWrong ?? []));
            Assert.DoesNotContain("\u2014", all);
            Assert.DoesNotContain("cut", all, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("hear", all, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("listen", all, StringComparison.OrdinalIgnoreCase);
        }
        foreach (ExperimentParameter p in e.Parameters)
        {
            double max = p.Unit == ParameterUnit.Speed ? 90 : p.Unit == ParameterUnit.Power ? 100 : double.MaxValue;
            Assert.All(p.Default, v => Assert.InRange(v, p.Min, Math.Min(p.Max, max)));
            Assert.InRange(p.Default.Count, p.MinCount, p.MaxCount);
            if (p.Unit == ParameterUnit.Speed) Assert.True(p.Max <= 90);
            if (p.Unit == ParameterUnit.Power) Assert.True(p.Max <= 100);
        }
    }

    [Theory]
    [MemberData(nameof(Numbers))]
    public void Later_steps_say_to_use_a_new_piece_and_every_step_says_to_number_it(int number)
    {
        Experiment e = ExperimentCatalog.Get(number);
        for (int i = 0; i < e.Steps.Count; i++)
        {
            string setUp = string.Join(" ", e.Steps[i].SetUp);
            Assert.Contains($"write \"{i + 1}\"", setUp);
            Assert.Contains("back right corner", setUp);
            if (i > 0 && number != 14) Assert.Contains("new piece", setUp);
            // The window adds the send line after the whole setup, so numbering the piece comes first.
            Assert.DoesNotContain("press Start", setUp);
            IReadOnlyList<StepSection> sections = StepSheet.Sections(e.Steps[i]);
            Assert.True(sections.ToList().FindIndex(s => s.Lines.Contains(StepSheet.SendLine)) > sections.ToList().FindIndex(s => s.Heading == "Set up"));
        }
    }

    [Fact]
    public void Experiments_13_to_17_are_one_block_in_number_order()
    {
        List<int> numbers = ExperimentCatalog.All.Select(x => x.Number).ToList();
        int at = numbers.IndexOf(13);
        Assert.Equal(new[] { 13, 14, 15, 16, 17 }, numbers.Skip(at).Take(5));
        Assert.Equal(numbers.OrderBy(n => n), numbers);
    }

    [Fact]
    public void Experiment_13_one_way_step_warns_it_is_untried_and_says_when_to_stop()
    {
        Experiment e = RowDirectionExperiment.Create();
        Assert.Equal(2, e.Parameters.Single(p => p.Name == "speeds").MinCount);
        Assert.DoesNotContain(FillSettingsText.UntriedText, string.Join(" ", e.Steps[0].SetUp));
        Assert.Contains(FillSettingsText.UntriedText, string.Join(" ", e.Steps[1].SetUp));
        Assert.Contains("If the head hits the side or the bars come out in the wrong place, press Stop on the laser and tell Chris.",
                        e.Steps[1].IfSomethingGoesWrong!);
    }

    [Fact]
    public void Experiments_15_and_16_later_steps_warn_they_are_untried()
    {
        foreach (Experiment e in new[] { RunUpExperiment.Create(), RowSpacingExperiment.Create() })
        {
            Assert.DoesNotContain(FillSettingsText.UntriedText, string.Join(" ", e.Steps[0].SetUp));
            foreach (ExperimentStep step in e.Steps.Skip(1)) Assert.Contains(FillSettingsText.UntriedText, string.Join(" ", step.SetUp));
        }
    }

    [Fact]
    public void Experiment_16_step_1_does_not_compare_with_earlier_pieces_and_meaning_is_row_step()
    {
        Experiment e = RowSpacingExperiment.Create();
        Assert.DoesNotContain("earlier", string.Join(" ", e.Steps[0].WatchFor));
        Assert.Contains("earlier pieces", string.Join(" ", e.Steps[1].WatchFor));
        Assert.Equal("Row step of each square: 1, 2 or 4", e.Parameters.Single(p => p.Name == "steps").Meaning);
    }

    [Fact]
    public void Experiment_17_asks_about_brown_haze_not_smoke()
    {
        Experiment e = BottomUpExperiment.Create();
        foreach (ExperimentStep step in e.Steps)
        {
            string watch = string.Join(" ", step.WatchFor);
            Assert.Contains("brown haze", watch);
            Assert.Contains("Above the square, below it, or both?", watch);
            Assert.DoesNotContain("smoke", watch);
        }
        Assert.Contains("less haze", string.Join(" ", e.Steps[1].WatchFor));
    }
}
