using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>
/// The engraveOrder setting (D60) must not change an experiment step that sets its own row form:
/// such a step is sent exactly as it was designed, whatever the settings say.
/// </summary>
public class EngraveOrderExperimentsTests
{
    private static LaserJob Build(int number, int step, EngraveOrder order)
    {
        Experiment experiment = ExperimentCatalog.Get(number);
        LaserSettings settings = new() { EngraveOrder = order };
        return experiment.Steps[step].BuildJob(new ExperimentContext(settings, ExperimentValues.Defaults(experiment)));
    }

    public static TheoryData<EngraveOrder> Orders() => new() { EngraveOrder.BackToFront, EngraveOrder.FrontToBack };

    [Theory]
    [MemberData(nameof(Orders))]
    public void Experiment_17_step_1_runs_top_down_and_step_2_bottom_up(EngraveOrder order)
    {
        DecodedJob down = JobDecoder.Decode(Build(17, 0, order).Bytes);
        DecodedJob up = JobDecoder.Decode(Build(17, 1, order).Bytes);

        Assert.True(down.Rows.First().Y < down.Rows.Last().Y);
        Assert.True(up.Rows.First().Y > up.Rows.Last().Y);
        Assert.True(down.BurnedPixels(1).SetEquals(up.BurnedPixels(1)));
    }

    public static TheoryData<int> ExactExperiments() => new() { 7, 13, 15, 16, 17 };

    [Theory]
    [MemberData(nameof(ExactExperiments))]
    public void Steps_that_set_their_own_row_form_are_the_same_under_either_order(int number)
    {
        Experiment experiment = ExperimentCatalog.Get(number);
        for (int step = 0; step < experiment.Steps.Count; step++)
        {
            if (experiment.Steps[step].Build is null) continue;
            byte[] backToFront = Build(number, step, EngraveOrder.BackToFront).Bytes;
            byte[] frontToBack = Build(number, step, EngraveOrder.FrontToBack).Bytes;
            Assert.True(backToFront.SequenceEqual(frontToBack), $"Experiment {number} step {step + 1}");
        }
    }

    [Fact]
    public void An_experiment_that_sets_no_row_form_still_follows_the_setting()
    {
        DecodedJob backToFront = JobDecoder.Decode(Build(1, 0, EngraveOrder.BackToFront).Bytes);
        DecodedJob frontToBack = JobDecoder.Decode(Build(1, 0, EngraveOrder.FrontToBack).Bytes);

        DecodedRow firstBack = backToFront.Rows.First();
        DecodedRow firstFront = frontToBack.Rows.First();
        Assert.True(firstFront.Y > firstBack.Y, "front to back starts nearer the front");
        Assert.True(frontToBack.Rows[0].Y > frontToBack.Rows[1].Y || frontToBack.Rows[0].Pen != frontToBack.Rows[1].Pen);
    }
}
