using MercuryLaser.Configuration;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>Experiment 29 (how far ahead the laser reads), read back with JobDecoder.</summary>
public class ReadAheadExperimentTests
{
    private static readonly int[] Moves = [200, 150, 100, 80, 60, 40, 20, 0];

    private static byte[] Build(params (string Name, double[] Values)[] overrides)
    {
        Experiment experiment = ReadAheadExperiment.Create();
        Dictionary<string, IReadOnlyList<double>> values = overrides.ToDictionary(o => o.Name, o => (IReadOnlyList<double>)o.Values);
        return experiment.Steps[0].BuildJob(new ExperimentContext(new LaserSettings(), new ExperimentValues(experiment, values))).Bytes;
    }

    [Fact]
    public void Each_row_is_a_faint_box_its_own_number_of_idle_moves_new_settings_and_a_dark_box()
    {
        DecodedJob job = JobDecoder.Decode(Build());
        string[] blocks = job.CommandText[job.CommandText.IndexOf("RS", StringComparison.Ordinal)..].Split(";PU;VS");
        Assert.Equal(Moves.Length + 1, blocks.Length);
        Assert.Equal(Moves.Length, job.Redefinitions.Count);

        // The front row, 0, is first.
        for (int i = 0; i < Moves.Length; i++)
        {
            int row = Moves.Length - 1 - i, pen = row + 1;
            string afterLastBurn = blocks[i][blocks[i].LastIndexOf("PD", StringComparison.Ordinal)..];
            Assert.Equal(Moves[row], afterLastBurn.Split(';').Count(c => c.StartsWith("PU", StringComparison.Ordinal)));

            PenSetting before = i == 0 ? job.Pens[pen - 1] : job.Redefinitions[i - 1][pen - 1];
            Assert.Equal(new PenSetting(100, 10), before);
            Assert.Equal(new PenSetting(100, 90), job.Redefinitions[i][pen - 1]);
            // Nothing but this row's setting changes, so a block can only spoil its own left box.
            IReadOnlyList<PenSetting> all = i == 0 ? job.Pens : job.Redefinitions[i - 1];
            Assert.Equal(1, Enumerable.Range(0, 16).Count(p => all[p] != job.Redefinitions[i][p]));

            // Two boxes side by side, the left one first. The idle moves have not shifted anything.
            List<CutSegment> cuts = job.CutsFor(pen).ToList();
            Assert.Equal(8, cuts.Count);
            Assert.Equal(cuts[0].From, cuts[3].To);
            Assert.Equal(cuts[4].From, cuts[7].To);
            Assert.Equal(cuts[0].From.Y, cuts[4].From.Y);
            Assert.InRange(cuts[4].From.X - cuts[0].From.X, 196, 198);  // 10 mm
        }
    }

    [Fact]
    public void The_numbers_come_first_so_the_laser_is_busy_before_the_first_row()
    {
        DecodedJob job = JobDecoder.Decode(Build());
        int labels = job.Cuts.TakeWhile(cut => cut.Pen == 16).Count();
        Assert.Equal(job.CutsFor(16).Count(), labels);
        Assert.True(labels > 40, $"{labels} strokes");
    }

    [Fact]
    public void An_odd_number_of_idle_moves_shifts_nothing()
    {
        DecodedJob job = JobDecoder.Decode(Build(("moves", [51, 25, 0])));
        List<int> lefts = Enumerable.Range(1, 3).Select(pen => job.CutsFor(pen).First().From.X).ToList();
        Assert.Single(lefts.Distinct());
        Assert.All(Enumerable.Range(1, 3), pen => Assert.InRange(job.CutsFor(pen).ElementAt(4).From.X - lefts[0], 196, 198));
    }

    [Fact]
    public void Boxes_that_would_look_the_same_anyway_are_refused() =>
        Assert.Throws<InvalidOperationException>(() => Build(("lowPower", [90])));
}
