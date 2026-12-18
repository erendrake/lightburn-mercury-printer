using MercuryLaser.Conversion;
using MercuryLaser.Experiments;

namespace MercuryLaser.Tests.Experiments;

public class ExperimentMenuTests
{
    private static Experiment Make(int number, ExperimentGroup group, bool onlyWhenChrisAsks = false) => new(
        number, group, $"Test {number}", "", onlyWhenChrisAsks, [],
        [new ExperimentStep("Try it", "Plywood", ["Put in the board."], ["Look at it."], _ => new LaserJob([], ""))]);

    [Fact]
    public void Each_group_gets_a_heading_then_its_experiments_in_number_order()
    {
        IReadOnlyList<ExperimentMenuEntry> entries = ExperimentMenu.Entries(
        [
            Make(3, ExperimentGroup.MeasuringTheMachine),
            Make(2, ExperimentGroup.Everyday),
            Make(1, ExperimentGroup.Everyday),
        ]);

        Assert.Equal(
            ["Everyday", "1. Test 1", "2. Test 2", "Measuring the machine", "3. Test 3"],
            entries.Select(e => e.Text));
        Assert.Equal([true, false, false, true, false], entries.Select(e => e.IsHeading));
        Assert.Equal([0, 1, 2, 0, 3], entries.Select(e => e.Experiment?.Number ?? 0));
    }

    [Fact]
    public void Groups_with_no_experiments_get_no_heading()
    {
        IReadOnlyList<ExperimentMenuEntry> entries = ExperimentMenu.Entries([Make(5, ExperimentGroup.Stamps)]);

        Assert.Equal(["Stamps", "5. Test 5"], entries.Select(e => e.Text));
    }

    [Fact]
    public void Experiments_only_for_when_Chris_asks_say_so_after_the_title()
    {
        Assert.Equal("4. Test 4 (only when Chris asks)", ExperimentMenu.Label(Make(4, ExperimentGroup.OnlyWhenChrisAsks, onlyWhenChrisAsks: true)));
        Assert.Equal("4. Test 4", ExperimentMenu.Label(Make(4, ExperimentGroup.Everyday)));
    }

    [Fact]
    public void The_whole_catalog_is_listed_once_each_under_headings()
    {
        IReadOnlyList<ExperimentMenuEntry> entries = ExperimentMenu.Entries(ExperimentCatalog.All);

        Assert.True(entries[0].IsHeading);
        Assert.Equal(ExperimentCatalog.All.Select(e => e.Number).Order(),
            entries.Where(e => !e.IsHeading).Select(e => e.Experiment!.Number).Order());
    }

    [Fact]
    public void Moving_onto_a_heading_lands_on_the_nearest_experiment_in_the_same_direction()
    {
        IReadOnlyList<ExperimentMenuEntry> entries = ExperimentMenu.Entries(
            [Make(1, ExperimentGroup.Everyday), Make(2, ExperimentGroup.MeasuringTheMachine)]);
        // 0 heading, 1 exp 1, 2 heading, 3 exp 2

        Assert.Equal(3, ExperimentMenu.Selectable(entries, wanted: 2, previous: 1));     // going down
        Assert.Equal(1, ExperimentMenu.Selectable(entries, wanted: 2, previous: 3));     // going up
        Assert.Equal(1, ExperimentMenu.Selectable(entries, wanted: 0, previous: 1));     // nothing above: the first one below
        Assert.Equal(3, ExperimentMenu.Selectable(entries, wanted: 3, previous: 1));     // an experiment stays
    }

    [Fact]
    public void Out_of_range_keeps_the_previous_choice_and_no_experiments_gives_minus_one()
    {
        IReadOnlyList<ExperimentMenuEntry> entries = ExperimentMenu.Entries([Make(1, ExperimentGroup.Everyday)]);

        Assert.Equal(1, ExperimentMenu.Selectable(entries, wanted: -1, previous: 1));    // nothing selected (the list was cleared)
        Assert.Equal(1, ExperimentMenu.Selectable(entries, wanted: 2, previous: 1));
        Assert.Equal(1, ExperimentMenu.Selectable(entries, wanted: 0, previous: -1));    // the first pick: the first experiment

        IReadOnlyList<ExperimentMenuEntry> onlyHeadings = [new ExperimentMenuEntry("Everyday", null)];
        Assert.Equal(-1, ExperimentMenu.Selectable(onlyHeadings, wanted: 0, previous: -1));
        Assert.Empty(ExperimentMenu.Entries([]));
    }
}
