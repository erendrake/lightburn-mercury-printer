using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>Experiments 26 (matching shades) and 27 (every speed and power), read back with JobDecoder.</summary>
public class GridExperimentsTests
{
    private static readonly int[] Tens = [10, 20, 30, 40, 50, 60, 70, 80, 90];

    private static LaserJob Build(Experiment experiment, int step, Dictionary<string, IReadOnlyList<double>>? overrides = null) =>
        experiment.Steps[step].BuildJob(new ExperimentContext(new LaserSettings(), new ExperimentValues(experiment, overrides ?? [])));

    private static DecodedJob Decode(Experiment experiment, int step) => JobDecoder.Decode(Build(experiment, step).Bytes);

    [Fact]
    public void Experiment_26_steps_ask_for_the_same_powers_in_two_rows_on_the_same_spot()
    {
        Experiment experiment = GrayMatchExperiment.Create();
        DecodedJob shades = Decode(experiment, 0), plain = Decode(experiment, 1);

        Assert.All(shades.Rows, row => Assert.True(row.Gray));
        Assert.Equal(new PenSetting(200, 50), shades.Pens[0]);
        Assert.Equal(new byte[] { 20, 40, 60, 80, 100 }, shades.Rows[0].Pixels.Where(level => level > 0).Distinct().Order());
        Assert.Equal([10, 20, 30, 40, 50], plain.Pens.Take(5).Select(p => p.PowerPercent));
        Assert.All(plain.Pens.Take(5), p => Assert.Equal(200, p.SpeedTenths));

        (int left, int shadesTop, int right, int _) = shades.EngravedBounds(1);
        Assert.Equal(left, plain.EngravedBounds(1).Item1);
        Assert.Equal(right, plain.EngravedBounds(5).Item3);
        // Burned second and behind, so its soot blows away from the finished shades.
        Assert.True(plain.EngravedBounds(1).Item4 < shadesTop - 50, "The ordinary squares must be behind the shades.");
    }

    [Fact]
    public void Experiment_27_fills_all_81_squares_with_ten_settings()
    {
        DecodedJob job = Decode(MaterialGridExperiment.Create(), 0);
        Assert.Empty(job.Redefinitions);
        Assert.Empty(job.Cuts);
        byte[] levels = Tens.Select(p => (byte)MercuryMachine.GrayTop(p)).ToArray();
        for (int row = 0; row < 9; row++)
        {
            int pen = row + 1;
            Assert.Equal(new PenSetting((90 - 10 * row) * 10, 100), job.Pens[pen - 1]);
            List<DecodedRow> rows = job.Rows.Where(r => r.Pen == pen).ToList();
            Assert.InRange(rows.Count, 97, 100);                        // 5 mm at 500 DPI
            foreach (DecodedRow sent in rows)
            {
                Assert.Equal(levels, sent.Pixels.Where(level => level > 0).Distinct());
            }
        }
    }

    private static readonly int[] OutlineSteps = [.. Enumerable.Range(1, MaterialGridExperiment.OutlineParts)];

    [Fact]
    public void Experiment_27_outlines_every_pair_of_speed_and_power_once_in_order_over_six_jobs()
    {
        Experiment experiment = MaterialGridExperiment.Create();
        Assert.Equal(MaterialGridExperiment.SlowLinesStep, experiment.Steps.Count);

        List<PenSetting> used = [];
        List<CutSegment> squares = [];
        foreach (int step in OutlineSteps)
        {
            DecodedJob job = Decode(experiment, step);
            Assert.Empty(job.Redefinitions);                            // settings sent partway went wrong on the laser
            Assert.Empty(job.Rows);
            int count = Math.Min(16, 81 - squares.Count / 4);
            List<CutSegment> outlines = job.Cuts.Take(count * 4).ToList();
            Assert.Equal(Enumerable.Range(1, count).SelectMany(pen => Enumerable.Repeat(pen, 4)), outlines.Select(c => c.Pen));
            used.AddRange(Enumerable.Range(0, count).Select(i => job.Pens[i]));
            squares.AddRange(outlines);

            // Only the last job has more: the label strokes, in the label's own setting.
            List<CutSegment> rest = job.Cuts.Skip(count * 4).ToList();
            Assert.Equal(step == OutlineSteps[^1], rest.Count > 0);
            Assert.All(rest, cut => Assert.Equal(new PenSetting(150, 40), job.Pens[cut.Pen - 1]));
        }

        Assert.Equal(Tens.Reverse().SelectMany(speed => Tens.Select(power => new PenSetting(speed * 10, power))), used);

        // All six jobs share one grid: nine rows of nine places, left to right, front to back.
        List<(int X, int Y)> places = squares.Chunk(4).Select(s => (s.Min(c => c.From.X), s.Min(c => c.From.Y))).ToList();
        Assert.Equal(9, places.Select(p => p.X).Distinct().Count());
        Assert.Equal(9, places.Select(p => p.Y).Distinct().Count());
        Assert.Equal(places.OrderByDescending(p => p.Y).ThenBy(p => p.X), places);
    }

    [Fact]
    public void Experiment_27_asks_for_a_piece_that_holds_the_whole_grid_in_every_part()
    {
        Experiment experiment = MaterialGridExperiment.Create();
        string? whole = MaterialSize.For(experiment.Steps[0], Build(experiment, 0));
        Assert.NotNull(whole);
        Assert.All(OutlineSteps, step => Assert.Equal(whole, MaterialSize.For(experiment.Steps[step], Build(experiment, step))));
    }

    [Fact]
    public void Experiment_27_fills_burn_front_to_back_with_nothing_behind_the_slowest_row()
    {
        // The air runs from front to back (smaller Y), so soot must have no clean square or label in its way.
        LaserJob job = Build(MaterialGridExperiment.Create(), 0);
        List<double> backEdges = job.Picture!.Shapes.SkipLast(1).Select(s => s.Outlines.SelectMany(o => o).Min(p => p.Y)).ToList();
        Assert.Equal(backEdges.OrderDescending(), backEdges);
        Assert.All(job.Picture.Shapes[^1].Outlines.SelectMany(o => o), p => Assert.True(p.Y >= backEdges[^1]));

        DecodedJob decoded = JobDecoder.Decode(job.Bytes);
        List<int> sent = decoded.Rows.Where(r => r.Pen < 10).GroupBy(r => r.Pen).Select(g => g.Min(r => r.Y)).ToList();
        Assert.Equal(9, sent.Count);
        Assert.Equal(sent.OrderDescending(), sent);
        Assert.Equal(Enumerable.Range(1, 10), decoded.Rows.Select(r => r.Pen).Distinct());      // the labels last
    }

    [Fact]
    public void Experiment_27_fills_go_up_to_100_when_the_lists_do_and_the_outlines_say_they_cannot()
    {
        double[] powers = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100];
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["powers"] = powers, ["speeds"] = powers.Reverse().ToArray() };
        Experiment experiment = MaterialGridExperiment.Create();
        LaserJob fills = Build(experiment, 0, overrides);
        Assert.Empty(JobLimitCheck.Warnings(fills, new ExperimentLimits(MaxSpeed: 100)));
        Assert.NotEmpty(JobLimitCheck.Warnings(fills, new ExperimentLimits()));

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Build(experiment, 1, overrides));
        Assert.Equal("The outlines hold at most 95 squares, and these numbers ask for 100. Tell Chris.", error.Message);
    }

    [Theory]
    [InlineData(4, 4, 2)]                                               // 16 squares fill part 1, so the labels are alone in part 2
    [InlineData(3, 5, 1)]
    public void Experiment_27_with_a_small_grid_ends_early_and_says_so(int powers, int speeds, int parts)
    {
        Dictionary<string, IReadOnlyList<double>> overrides = new()
        {
            ["powers"] = Enumerable.Range(1, powers).Select(i => i * 10.0).ToArray(),
            ["speeds"] = Enumerable.Range(1, speeds).Select(i => i * 10.0).ToArray(),
        };
        Experiment experiment = MaterialGridExperiment.Create();
        int outlines = Enumerable.Range(1, parts).Sum(step => JobDecoder.Decode(Build(experiment, step, overrides).Bytes).Pens.Count(p => p.PowerPercent > 0));
        Assert.Equal(powers * speeds + 1, outlines);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Build(experiment, parts + 1, overrides));
        Assert.StartsWith("There is nothing left to draw", error.Message);
    }

    [Fact]
    public void Experiment_27_slow_lines_are_one_job_with_the_fast_rows_at_both_ends()
    {
        DecodedJob job = Decode(MaterialGridExperiment.Create(), MaterialGridExperiment.SlowLinesStep - 1);
        Assert.Empty(job.Redefinitions);
        Assert.Empty(job.Rows);

        int[] speeds = [90, 10, 5, 3, 1, 10, 90], powers = [40, 100];
        Assert.Equal(speeds.SelectMany(speed => powers.Select(power => new PenSetting(speed * 10, power))), job.Pens.Take(14));
        List<CutSegment> outlines = job.Cuts.Take(14 * 4).ToList();
        Assert.Equal(Enumerable.Range(1, 14).SelectMany(pen => Enumerable.Repeat(pen, 4)), outlines.Select(c => c.Pen));
        Assert.All(job.Cuts.Skip(14 * 4), cut => Assert.Equal(new PenSetting(150, 40), job.Pens[cut.Pen - 1]));

        // Seven rows of two, front (larger Y) to back, so the repeated speeds are at opposite ends.
        List<(int X, int Y)> places = outlines.Chunk(4).Select(s => (s.Min(c => c.From.X), s.Min(c => c.From.Y))).ToList();
        Assert.Equal(7, places.Select(p => p.Y).Distinct().Count());
        Assert.Equal(places.OrderByDescending(p => p.Y).ThenBy(p => p.X), places);

        // 20 mm wide, so the head has room to get past speed 10 on the front and back lines. Only 10 mm deep.
        Assert.All(outlines.Chunk(4), box =>
        {
            Assert.InRange(box.Max(c => c.From.X) - box.Min(c => c.From.X), 393, 395);
            Assert.InRange(box.Max(c => c.From.Y) - box.Min(c => c.From.Y), 196, 198);
        });
    }

    [Fact]
    public void Experiment_27_slow_lines_refuse_more_squares_than_one_job_holds()
    {
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["slowPowers"] = [40, 70, 100] };
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => Build(MaterialGridExperiment.Create(), MaterialGridExperiment.SlowLinesStep - 1, overrides));
        Assert.Equal("The slow lines hold at most 15 squares, and these numbers ask for 21. Tell Chris.", error.Message);
    }

    [Fact]
    public void The_label_font_has_every_character_the_labels_use()
    {
        Assert.NotEmpty(BlockFont.Dots("0123456789.% POWER SPEED"));
        Assert.All("0123456789.%POWERSPEED", c => Assert.NotEmpty(BlockFont.Strokes(c.ToString())));
        Assert.Equal(4, BlockFont.Strokes("7").Count);                  // the bar, its corner, the slant, the stem
        Assert.Throws<ArgumentException>(() => BlockFont.Dots("?"));
    }
}
