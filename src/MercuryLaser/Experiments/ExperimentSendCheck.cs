using MercuryLaser.Conversion;
using MercuryLaser.Sending;

namespace MercuryLaser.Experiments;

/// <summary>
/// Decides what happens when Send is clicked in the Experiments window. A job past the limits
/// in experiments.json is refused, whatever else is true. The very same job as the last one
/// sent asks first: "last" by this window, or by the send log, so closing and opening the
/// window again (as dad does after Chris changes experiments.json) still asks.
/// </summary>
public static class ExperimentSendCheck
{
    private const string TellChris = "Tell Chris.";

    /// <summary>
    /// The status line refusing a job past the limits, or null when it is within them. It ends
    /// with "Tell Chris." once, whether or not the check's own sentences already say it.
    /// </summary>
    public static string? LimitRefusal(LaserJob job, ExperimentLimits limits)
    {
        IReadOnlyList<string> warnings = JobLimitCheck.Warnings(job, limits);
        if (warnings.Count == 0) return null;
        IEnumerable<string> plain = warnings.Select(w => w.EndsWith(" " + TellChris, StringComparison.Ordinal) ? w[..^(TellChris.Length + 1)] : w);
        return string.Join(" ", plain) + " " + TellChris;
    }

    /// <param name="job">The step's job.</param>
    /// <param name="limits">The limits from experiments.json.</param>
    /// <param name="window">The last job this window sent.</param>
    /// <param name="log">The send log every window writes to.</param>
    public static SendDecision Decide(LaserJob job, ExperimentLimits limits, LastSentJob window, SendLog log)
    {
        if (LimitRefusal(job, limits) is string refusal) return new SendDecision(SendDecisionKind.Refuse, refusal);

        DateTimeOffset? byWindow = window.SentBefore(job.Bytes);
        DateTimeOffset? byLog = log.LastSuccessful(job.Bytes)?.When;
        DateTimeOffset? when = byWindow is null ? byLog : byLog is null ? byWindow : (byWindow > byLog ? byWindow : byLog);
        return when is DateTimeOffset sent
            ? new SendDecision(SendDecisionKind.Ask, SendConcerns.Question([SendConcerns.SentAgain(sent)]))
            : new SendDecision(SendDecisionKind.Send, "");
    }
}
