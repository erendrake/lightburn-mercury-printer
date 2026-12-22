using System.Diagnostics;
using MercuryLaser.Configuration;

namespace MercuryLaser.Sending;

/// <summary>
/// Sends one finished job and writes down what happened, in the send log and the diary. The
/// window and the command line both send through here, so every attempt is on record
/// whichever was used.
/// </summary>
/// <param name="sendLog">The record of every attempt.</param>
/// <param name="activity">The diary.</param>
/// <param name="diaryName">Put in front of each diary line, to tell who sent it. Empty for the window.</param>
public sealed class SendRunner(SendLog sendLog, ActivityLog activity, string diaryName = "")
{
    /// <summary>
    /// Sends the job and waits until it has gone or failed. A failure comes back in the
    /// result; nothing is thrown.
    /// </summary>
    /// <param name="report">What the person was shown about the job. Kept beside it.</param>
    /// <param name="name">What to call the job in the diary (a file name, or "Experiment 7, step 2").</param>
    /// <param name="file">What the send log records as the file: the full path, when there is one.</param>
    /// <param name="progress">Told about each try that failed and will be repeated.</param>
    /// <param name="percentSent">Told how much of the job has gone out, as <see cref="JobBytes.Write"/> describes.</param>
    public SendResult Send(LaserSettings settings, byte[] job, string report, string name, string file,
                           Action<SendProgress>? progress = null, Action<int>? percentSent = null)
    {
        string target = JobSender.Target(settings);
        Write($"Sending {name}, {job.Length:N0} bytes, to {target}.");
        Stopwatch clock = Stopwatch.StartNew();

        // A try that failed and is about to be repeated: write down why, then say so.
        void Report(SendProgress step)
        {
            Write(step.Message, step.Detail);
            progress?.Invoke(step);
        }

        try
        {
            SendOutcome outcome = JobSender.Send(settings, job, Report, percentSent: percentSent);
            string onTry = outcome.Tries > 1 ? $" on try {outcome.Tries}" : "";
            sendLog.Record(file, job, report, target, sent: true, "Sent", outcome.Tries, outcome.Took.TotalSeconds);
            Write($"Sent{onTry}, in {outcome.Took.TotalSeconds:0.0} seconds.");
            return new SendResult(outcome.Tries, null);
        }
        catch (Exception e)
        {
            // The message is ours and written for the person. The system's own wording goes to the logs.
            SendFailedException? failure = e as SendFailedException;
            string detail = failure?.Detail ?? e.GetType().Name;
            int tries = failure?.Tries ?? 1;
            sendLog.Record(file, job, report, target, sent: false, e.Message, tries, clock.Elapsed.TotalSeconds, detail);
            Write("Not sent: " + e.Message, detail);
            return new SendResult(tries, e);
        }
    }

    private void Write(string message, string detail = "") =>
        activity.Write(diaryName.Length > 0 ? $"{diaryName}: {message}" : message, detail);
}
