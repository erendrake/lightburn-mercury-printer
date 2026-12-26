using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>Dad drags an experiment about on the table: every step moves by the same amount, and never off the bed.</summary>
public class MovedExperimentTests
{
    private static readonly Point2 Nowhere = new(0, 0);

    public static TheoryData<int> Movable => [.. ExperimentCatalog.All.Where(e => e.CanMove).Select(e => e.Number)];

    private static ExperimentContext Context(Experiment experiment, Point2 move) =>
        new(new LaserSettings(), ExperimentValues.Defaults(experiment)) { MoveMm = move };

    private static IEnumerable<ExperimentStep> Sending(Experiment experiment) => experiment.Steps.Where(s => s.Build is not null);

    /// <summary>The left and back edge of everything burned, in millimetres, read from the bytes.</summary>
    private static Point2 BurnedCorner(LaserJob job)
    {
        DecodedJob decoded = JobDecoder.Decode(job.Bytes);
        string resolution = decoded.Commands.First(c => c.StartsWith("ESC*t", StringComparison.Ordinal));
        int dpi = int.Parse(resolution["ESC*t".Length..^1]);
        List<int> xs = [], ys = [];
        foreach (CutSegment cut in decoded.Cuts)
        {
            xs.AddRange([cut.From.X, cut.To.X]);
            ys.AddRange([cut.From.Y, cut.To.Y]);
        }

        foreach (DecodedRow row in decoded.Rows)
        {
            List<int> burned = row.BurnedXs().ToList();
            if (burned.Count == 0) continue;
            xs.Add(burned.Min());
            ys.Add(row.Y);
        }

        return new Point2(Length.Millimetres(xs.Min() - MercuryMachine.XOffset(dpi), dpi), Length.Millimetres(ys.Min(), dpi));
    }

    [Theory]
    [MemberData(nameof(Movable))]
    public void Every_step_burns_the_same_distance_away(int number)
    {
        Experiment experiment = ExperimentCatalog.Get(number);
        Point2 move = new(203.2, -101.6);                               // 8 and 4 inches: whole pixels at every resolution
        foreach (ExperimentStep step in Sending(experiment))
        {
            Point2 usual = BurnedCorner(step.BuildJob(Context(experiment, Nowhere)));
            LaserJob job = step.BuildJob(Context(experiment, move));
            Point2 moved = BurnedCorner(job);
            Assert.InRange(moved.X - usual.X, move.X - 0.11, move.X + 0.11);
            Assert.InRange(moved.Y - usual.Y, move.Y - 0.11, move.Y + 0.11);

            // The picture dad drags on shows the same, and says how far it went.
            Point2 by = ExperimentLayout.MovedBy(step, Context(experiment, move), job);
            Assert.InRange(by.X, move.X - 0.11, move.X + 0.11);
            Assert.InRange(by.Y, move.Y - 0.11, move.Y + 0.11);
        }
    }

    [Theory]
    [MemberData(nameof(Movable))]
    public void A_move_past_the_edge_stops_at_the_edge(int number)
    {
        Experiment experiment = ExperimentCatalog.Get(number);
        foreach (Point2 far in new[] { new Point2(2000, 2000), new Point2(-2000, -2000) })
        {
            foreach (ExperimentStep step in Sending(experiment))
            {
                WorkBox box = WorkBox.Of(step.BuildJob(Context(experiment, far)))!;
                Assert.InRange(box.LeftMm, -0.05, 597);
                Assert.InRange(box.TopMm, -0.05, 410);
                Assert.InRange(box.RightMm, 0, 597.05);
                Assert.InRange(box.BottomMm, 0, 410.05);
            }
        }
    }

    [Fact]
    public void Experiment_17_keeps_the_room_in_front_of_it_when_dragged_to_the_front()
    {
        // If the laser drops the minus sign, step 2's rows run forward from the square, 12.5 mm of them.
        Experiment experiment = ExperimentCatalog.Get(17);
        WorkBox box = WorkBox.Of(experiment.Steps[1].BuildJob(Context(experiment, new Point2(0, 500))))!;
        Assert.True(box.BottomMm + 12.5 <= 410, $"front edge {box.BottomMm} mm");
    }

    [Fact]
    public void Only_the_two_that_must_stay_where_they_are_cannot_move() =>
        Assert.Equal([5, 18], ExperimentCatalog.All.Where(e => !e.CanMove).Select(e => e.Number));

    [Fact]
    public void Steps_that_burn_on_the_last_steps_piece_share_one_box()
    {
        List<(int, int)> same = [];
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            for (int i = 0; i < experiment.Steps.Count; i++)
            {
                if (!experiment.Steps[i].SamePiece) continue;
                same.Add((experiment.Number, i + 1));
                ExperimentContext context = Context(experiment, new Point2(9999, -9999));       // cut short at the edge, by the same amount
                Assert.Equal(WorkBox.Of(experiment.Steps[i - 1].BuildJob(context)), WorkBox.Of(experiment.Steps[i].BuildJob(context)));
            }
        }

        Assert.Equal([(11, 2), (21, 2), (26, 2), (27, 3), (27, 4), (27, 5), (27, 6), (27, 7), (28, 2)], same);
    }

    [Fact]
    public void Dad_is_told_where_the_material_goes_once_it_has_moved()
    {
        Experiment experiment = ExperimentCatalog.Get(9);
        ExperimentStep step = experiment.Steps[0];
        LaserJob job = step.BuildJob(Context(experiment, new Point2(100, -50)));
        string size = MaterialSize.For(step, job, moved: true)!;
        Assert.Equal(
            "It must be at least 4 inches (102 mm) wide and 2 inches (51 mm) deep. The shapes start 4.3 inches (110 mm) from the left edge of the table " +
            "and 2.4 inches (60 mm) from the front edge. Lay the material under them, with some to spare on every side.", size);

        Assert.Contains(StepSheet.Sections(step, size, moved: true), s => s.Lines.Contains(StepSheet.MovedLine));
        // A step on the last step's piece must not say to lay it down again.
        Experiment twoRows = ExperimentCatalog.Get(26);
        ExperimentStep second = twoRows.Steps[1];
        string same = MaterialSize.For(second, second.BuildJob(Context(twoRows, new Point2(100, -50))), moved: true)!;
        Assert.DoesNotContain("Lay the material", same);
        Assert.DoesNotContain(StepSheet.Sections(second, same, moved: true), s => s.Lines.Contains(StepSheet.MovedLine));

        Assert.DoesNotContain(StepSheet.Sections(step, size), s => s.Lines.Contains(StepSheet.MovedLine));
    }
}
