using System.Text.Json.Serialization;

namespace MercuryLaser.Experiments;

/// <summary>What dad said about one experiment step he sent. One line of the results file.</summary>
/// <param name="SentAt">When the job was sent. Together with <paramref name="JobHash"/> it finds the line in the send log.</param>
/// <param name="Step">The step, as the send log names it: "Experiment 19, version 2, step 1".</param>
/// <param name="JobHash">The job's fingerprint, the same one the send log uses.</param>
/// <param name="Material">What it was burned on.</param>
/// <param name="Restarted">Whether the laser was switched off and on just before.</param>
/// <param name="WhatHappened">The result, in his words.</param>
public sealed record ExperimentResult(
    DateTimeOffset SentAt, string Step, string JobHash, string Material, RestartAnswer Restarted, string WhatHappened)
{
    /// <summary>True when nothing was filled in, so there is nothing worth keeping.</summary>
    [JsonIgnore]
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Material) && Restarted == RestartAnswer.NotAnswered && string.IsNullOrWhiteSpace(WhatHappened);

    /// <summary>The result as a sentence for the diary.</summary>
    public string Describe()
    {
        string restarted = Restarted switch
        {
            RestartAnswer.Yes => "yes",
            RestartAnswer.No => "no",
            RestartAnswer.NotSure => "not sure",
            _ => "not answered",
        };
        return $"Result of {Step}. Material: {OrBlank(Material)}. Restarted just before: {restarted}. What happened: {OrBlank(WhatHappened)}";
    }

    private static string OrBlank(string text) => string.IsNullOrWhiteSpace(text) ? "not answered" : text.Trim();
}
