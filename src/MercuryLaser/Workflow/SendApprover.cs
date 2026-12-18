using MercuryLaser.Sending;

namespace MercuryLaser.Workflow;

/// <summary>
/// Everything between a click on Send and the job going out: look at LightBurn once more,
/// read the drawing again so the last saved version is sent, ask the one question if there
/// is anything to ask, and then make sure nothing changed while the question was open.
/// </summary>
/// <param name="gate">Held shut from start to finish, so the drawing cannot be swapped meanwhile.</param>
/// <param name="prepare">Reads the drawing again and shows it. Null when it cannot be used; the window says why.</param>
/// <param name="lookForBlock">Looks whether something stops sending right now, shows it, and returns it. Null when nothing does.</param>
/// <param name="ask">Asks a yes-or-no question and returns true for yes.</param>
public sealed class SendApprover(SendGate gate, Func<PreparedJob?> prepare, Func<string?> lookForBlock, Func<string, bool> ask, SendLog log)
{
    public const string ChangedMeanwhile =
        "Not sent: the drawing was saved again while the question was open. Check it, then click Send to laser.";

    /// <param name="machineProblem">What is wrong with the machine set up in LightBurn, or null.</param>
    /// <param name="unsavedChanges">LightBurn has changes to the drawing that are not in the file.</param>
    /// <param name="fileName">The drawing's file name, for the question.</param>
    public SendApproval Approve(string? machineProblem, bool unsavedChanges, string fileName)
    {
        if (gate.Busy) return SendApproval.No;
        gate.Deciding = true;
        try
        {
            if (PreparedOrNull() is not PreparedJob asked) return SendApproval.No;

            // One question for everything worth a second thought.
            IReadOnlyList<string> concerns = SendConcerns.For(
                machineProblem, unsavedChanges, fileName, log.SentJustNow(asked.Job.Bytes, SendConcerns.JustSentWindow));
            if (concerns.Count == 0) return new SendApproval(asked);
            if (!ask(SendConcerns.Question(concerns))) return SendApproval.No;

            // The question can stay open for minutes. The answer was about the drawing as it was when it came up.
            if (PreparedOrNull() is not PreparedJob now) return SendApproval.No;
            return now.Job.Bytes.AsSpan().SequenceEqual(asked.Job.Bytes)
                ? new SendApproval(now)
                : new SendApproval(null, ChangedMeanwhile);
        }
        finally
        {
            gate.Deciding = false;
        }
    }

    private PreparedJob? PreparedOrNull() =>
        lookForBlock() is null && prepare() is PreparedJob job && gate.NotReadyStatus is null ? job : null;
}
