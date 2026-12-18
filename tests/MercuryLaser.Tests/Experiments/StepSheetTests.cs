using MercuryLaser.Conversion;
using MercuryLaser.Experiments;

namespace MercuryLaser.Tests.Experiments;

public class StepSheetTests
{
    private static readonly ExperimentStep Sends = new(
        "Air off", "A scrap of plain wood, at least 6 x 4 inches.",
        ["Lay the wood in the front-left corner.", "Focus on the wood as usual."],
        ["A square is filled.", "No air blows."],
        _ => new LaserJob([], ""),
        ["If it smokes a lot, press Stop."],
        "RS0");

    private static readonly ExperimentStep Talks = new("Look at it", "", ["Take the wood out."], ["Tell Chris what you see."], null);

    private static Experiment Make(params ExperimentStep[] steps) => new(
        8, ExperimentGroup.Everyday, "Does the air turn on?", "Air test.", false,
        [new ExperimentParameter("power", "How strong", ParameterUnit.Power, [40], 1, 100)],
        steps);

    [Fact]
    public void The_heading_names_the_experiment_and_the_step_out_of_how_many()
    {
        Assert.Equal("EXPERIMENT 8  -  STEP 2 OF 3", StepSheet.Heading(Make(Sends, Sends, Talks), 1));
    }

    [Fact]
    public void A_step_that_sends_lists_what_is_needed_the_setup_the_send_line_and_what_to_see()
    {
        IReadOnlyList<StepSection> sections = StepSheet.Sections(Sends);

        Assert.Equal(["You need:", "Set up", "", "What you should see", "If something goes wrong"], sections.Select(s => s.Heading));
        Assert.Equal(["A scrap of plain wood, at least 6 x 4 inches."], sections[0].Lines);
        Assert.False(sections[0].Numbered);
        Assert.True(sections[1].Numbered);
        Assert.Equal(Sends.SetUp, sections[1].Lines);
        Assert.Equal([StepSheet.SendLine], sections[2].Lines);
        Assert.Equal("Then click Send, and press Start on the laser.", StepSheet.SendLine);
        Assert.True(sections[3].Numbered);
        Assert.Equal(Sends.WatchFor, sections[3].Lines);
        Assert.Equal(Sends.IfSomethingGoesWrong, sections[4].Lines);
    }

    [Fact]
    public void A_step_with_nothing_to_send_has_no_send_line_and_no_empty_sections()
    {
        IReadOnlyList<StepSection> sections = StepSheet.Sections(Talks);

        Assert.Equal(["Set up", "What you should see"], sections.Select(s => s.Heading));
    }

    [Fact]
    public void The_line_for_Chris_has_the_notes_and_the_values()
    {
        Experiment experiment = Make(Sends);
        string line = StepSheet.ForChris(experiment, Sends, ExperimentValues.Defaults(experiment));

        Assert.Equal("For Chris: Air test. RS0. power 40", line);
    }

    [Fact]
    public void The_line_for_Chris_leaves_out_what_is_empty()
    {
        Experiment experiment = new(9, ExperimentGroup.Everyday, "T", "", false, [], [Talks]);

        Assert.Equal("For Chris: nothing to note.", StepSheet.ForChris(experiment, Talks, ExperimentValues.Defaults(experiment)));
    }

    [Fact]
    public void Every_catalog_step_shows_the_send_line_exactly_when_it_sends()
    {
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            for (int i = 0; i < experiment.Steps.Count; i++)
            {
                ExperimentStep step = experiment.Steps[i];
                IReadOnlyList<StepSection> sections = StepSheet.Sections(step);
                Assert.NotEmpty(sections);
                // A step that sends shows exactly one send line: the usual one, or the send-only one when dad must not press Start.
                bool usual = sections.Any(s => s.Lines.Contains(StepSheet.SendLine));
                bool sendOnly = sections.Any(s => s.Lines.Contains(StepSheet.SendOnlyLine));
                Assert.Equal(step.Build is not null && step.StartAfterSending, usual);
                Assert.Equal(step.Build is not null && !step.StartAfterSending, sendOnly);
            }
        }
    }

    // Things dad does while the job runs. The window shows the send line after the setup, so these belong in what to watch for.
    private static readonly string[] DuringTheRun = ["Keep the timer running", "as the head", "while the head", "when the head stops", "when the head finishes", "stop the timer"];

    [Fact]
    public void No_catalog_setup_asks_for_something_done_during_the_run()
    {
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            for (int i = 0; i < experiment.Steps.Count; i++)
            {
                foreach (string line in experiment.Steps[i].SetUp)
                {
                    string? found = DuringTheRun.FirstOrDefault(phrase => line.Contains(phrase, StringComparison.OrdinalIgnoreCase));
                    Assert.True(found is null, $"Experiment {experiment.Number}, step {i + 1} setup has \"{found}\", which happens during the run: \"{line}\"");
                }
            }
        }
    }

    [Fact]
    public void Experiment_14_readies_the_timer_in_setup_and_reads_it_during_the_run()
    {
        ExperimentStep step = ExperimentCatalog.Get(14).Steps[0];

        Assert.Equal("Have a timer ready. Start it when the head starts moving.", step.SetUp[^1]);
        Assert.Equal("Keep the timer running. Write down the time on it as the head finishes each square, from the left.", step.WatchFor[0]);
        Assert.True(step.WatchFor.ToList().IndexOf("When the head stops, stop the timer.") > 0);
    }

    [Fact]
    public void No_catalog_setup_repeats_the_send_line_in_its_own_words()
    {
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            for (int i = 0; i < experiment.Steps.Count; i++)
            {
                foreach (string line in experiment.Steps[i].SetUp)
                {
                    Assert.False(line.Contains("press Start", StringComparison.OrdinalIgnoreCase) || line.Contains("Send the job", StringComparison.OrdinalIgnoreCase),
                        $"Experiment {experiment.Number}, step {i + 1} says to send or start: \"{line}\"");
                }
            }
        }
    }
}
