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
        Assert.True(plain.EngravedBounds(1).Item4 < shadesTop - 90, "The ordinary squares must be behind the shades.");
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
            Assert.InRange(rows.Count, 156, 159);                       // 8 mm at 500 DPI
            foreach (DecodedRow sent in rows)
            {
                Assert.Equal(levels, sent.Pixels.Where(level => level > 0).Distinct());
            }
        }
    }

    [Fact]
    public void Experiment_27_outlines_every_pair_of_speed_and_power_once_in_order()
    {
        DecodedJob job = Decode(MaterialGridExperiment.Create(), 1);
        Assert.Equal(5, job.Redefinitions.Count);
        Assert.All(job.Redefinitions, sent => Assert.Equal(16, sent.Count));
        Assert.Empty(job.Rows);
        Assert.True(job.Cuts.Count > 81 * 4, "The labels come after the squares.");

        // Follow the commands as the laser would: which setting is in force for each outline.
        List<PenSetting> table = [.. job.Pens], used = [];
        int next = 0;
        for (int i = 0; i < 81 * 4; i += 4)
        {
            int square = i / 4;
            if (square > 0 && square % 16 == 0) table = job.Redefinitions[next++];
            used.Add(table[job.Cuts[i].Pen - 1]);
        }

        Assert.Equal(Tens.Reverse().SelectMany(speed => Tens.Select(power => new PenSetting(speed * 10, power))), used);
        Assert.Equal(job.Redefinitions.Count, next);

        // Everything after the squares is label strokes, in the label's own setting.
        Assert.All(job.Cuts.Skip(81 * 4), cut => Assert.Equal(new PenSetting(150, 40), table[cut.Pen - 1]));

        // Each set goes out between the outlines it belongs to, 16 at a time.
        List<int> outlinesBefore = [];
        int lines = 0;
        for (int i = 0; i < job.Commands.Count; i++)
        {
            if (job.Commands[i].StartsWith("PD")) lines++;
            if (job.Commands[i].StartsWith("VS") && !job.Commands[i - 1].StartsWith("FS") && lines > 0) outlinesBefore.Add(lines / 4);
        }

        Assert.Equal([16, 32, 48, 64, 80], outlinesBefore);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Experiment_27_burns_front_to_back_with_nothing_behind_the_slowest_row(int step)
    {
        // The air runs from front to back (smaller Y), so soot must have no clean square or label in its way.
        LaserJob job = Build(MaterialGridExperiment.Create(), step);
        List<double> backEdges = job.Picture!.Shapes.SkipLast(1).Select(s => s.Outlines.SelectMany(o => o).Min(p => p.Y)).ToList();
        Assert.Equal(backEdges.OrderDescending(), backEdges);
        Assert.All(job.Picture.Shapes[^1].Outlines.SelectMany(o => o), p => Assert.True(p.Y >= backEdges[^1]));

        DecodedJob decoded = JobDecoder.Decode(job.Bytes);
        List<int> sent = step == 0
            ? decoded.Rows.Where(r => r.Pen < 10).GroupBy(r => r.Pen).Select(g => g.Min(r => r.Y)).ToList()
            : decoded.Cuts.Take(81 * 4).Chunk(9 * 4).Select(row => row.Min(c => c.From.Y)).ToList();
        Assert.Equal(9, sent.Count);
        Assert.Equal(sent.OrderDescending(), sent);

        // The labels are written last.
        if (step == 0) Assert.Equal(Enumerable.Range(1, 10), decoded.Rows.Select(r => r.Pen).Distinct());
    }

    [Fact]
    public void Experiment_27_goes_up_to_100_when_the_lists_do()
    {
        double[] powers = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100];
        Dictionary<string, IReadOnlyList<double>> overrides = new() { ["powers"] = powers, ["speeds"] = powers.Reverse().ToArray() };
        for (int step = 0; step < 2; step++)
        {
            LaserJob job = Build(MaterialGridExperiment.Create(), step, overrides);
            Assert.Null(SettingsBlockCheck.Problem(job.Bytes));
            Assert.Empty(JobLimitCheck.Warnings(job, new ExperimentLimits(MaxSpeed: 100)));
            Assert.NotEmpty(JobLimitCheck.Warnings(job, new ExperimentLimits()));
        }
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
