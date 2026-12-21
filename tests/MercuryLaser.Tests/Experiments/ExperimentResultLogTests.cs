using MercuryLaser.Experiments;
using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>What dad says about a step, and where it is kept.</summary>
public sealed class ExperimentResultLogTests : IDisposable
{
    private static readonly ExperimentResult Example = new(
        new DateTimeOffset(2026, 12, 20, 14, 5, 0, TimeSpan.Zero), "Experiment 19, version 2, step 1", "abc123",
        "Cardboard", RestartAnswer.Yes, "Faint,\r\nthen dark");

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Each_result_is_one_line_in_the_results_file_and_one_in_the_diary()
    {
        string diary = Path.Combine(_folder.Path, "activity.log");
        ExperimentResultLog log = new(_folder.Path, new ActivityLog(diary));

        Assert.True(log.Add(Example));
        Assert.True(log.Add(Example with { Restarted = RestartAnswer.NotSure }));

        string[] lines = File.ReadAllLines(Path.Combine(_folder.Path, ExperimentResultLog.FileName));
        Assert.Equal(2, lines.Length);
        Assert.DoesNotContain("IsEmpty", lines[0]);
        Assert.Contains("\"JobHash\":\"abc123\"", lines[0]);
        Assert.Contains("\"Restarted\":\"Yes\"", lines[0]);
        Assert.Contains("\"Restarted\":\"NotSure\"", lines[1]);
        Assert.Contains("Result of Experiment 19, version 2, step 1. Material: Cardboard. Restarted just before: yes. What happened: Faint, then dark",
                        File.ReadAllLines(diary)[0]);
    }

    [Fact]
    public void A_folder_that_cannot_be_written_is_reported_not_thrown()
    {
        string file = Path.Combine(_folder.Path, "in-the-way");
        File.WriteAllText(file, "");
        ExperimentResultLog log = new(file, new ActivityLog(Path.Combine(_folder.Path, "activity.log")));

        Assert.False(log.Add(Example));
    }

    [Fact]
    public void Only_a_result_with_no_answers_at_all_is_empty()
    {
        ExperimentResult blank = Example with { Material = " ", Restarted = RestartAnswer.NotAnswered, WhatHappened = "" };
        Assert.True(blank.IsEmpty);
        Assert.False((blank with { Restarted = RestartAnswer.No }).IsEmpty);
        Assert.False((blank with { WhatHappened = "It worked" }).IsEmpty);
    }
}
