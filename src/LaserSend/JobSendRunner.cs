using System.Windows.Forms;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Sending;

namespace LaserSend;

/// <summary>
/// Sends one finished job and records what happened: the activity diary, the send log and
/// the status text. Shared by the main window and the Experiments window. It does not touch
/// either window's buttons; the caller disables and enables its own.
/// </summary>
internal sealed class JobSendRunner(SendLog sendLog, ActivityLog activity, Control owner)
{
    /// <summary>Sends <paramref name="job"/> and tells <paramref name="showStatus"/> how it went.</summary>
    /// <param name="logName">What to call the job in the send log and the diary (a file name, or "Experiment 7, step 2").</param>
    /// <param name="logFile">What the send log records as the file, when that is more than <paramref name="logName"/> (the main window records the full path). Defaults to <paramref name="logName"/>.</param>
    /// <param name="showStatus">Called on the window's thread.</param>
    /// <param name="startAfterSending">False when the person should not press Start after this send (an experiment step that only stores the job).</param>
    /// <returns>True when the job was sent.</returns>
    public async Task<bool> SendAsync(LaserSettings settings, LaserJob job, string logName, Action<string, MessageKind> showStatus,
                                  string? logFile = null, bool startAfterSending = true)
    {
        string target = $"{settings.Host} ({JobSender.Describe(settings)})";

        showStatus("Sending...", MessageKind.Neutral);
        activity.Write($"Sending {logName}, {job.Bytes.Length:N0} bytes, to {target}.");
        DateTime started = DateTime.Now;

        // A try that failed and is about to be repeated: say so, and write down why.
        void Report(SendProgress progress)
        {
            activity.Write(progress.Message, progress.Detail);
            if (!owner.IsDisposed) owner.BeginInvoke(() => showStatus(progress.Message, MessageKind.Warning));
        }

        try
        {
            SendOutcome outcome = await Task.Run(() => JobSender.Send(settings, job.Bytes, Report));
            string tries = outcome.Tries > 1 ? $" on try {outcome.Tries}" : "";
            sendLog.Record(logFile ?? logName, job.Bytes, job.Report, target, sent: true, "Sent", outcome.Tries, outcome.Took.TotalSeconds);
            activity.Write($"Sent{tries}, in {outcome.Took.TotalSeconds:0.0} seconds.");
            showStatus(SentStatus.Text(DateTime.Now, outcome.Tries, startAfterSending), MessageKind.Good);
            return true;
        }
        catch (Exception e)
        {
            // The message is ours and written for the person. The system's own wording goes to the logs.
            SendFailedException? failure = e as SendFailedException;
            string detail = failure?.Detail ?? e.GetType().Name;
            double seconds = (DateTime.Now - started).TotalSeconds;
            sendLog.Record(logFile ?? logName, job.Bytes, job.Report, target, sent: false, e.Message, failure?.Tries ?? 1, seconds, detail);
            activity.Write("Not sent: " + e.Message, detail);
            showStatus("Not sent: " + e.Message, MessageKind.Error);
            return false;
        }
    }
}
