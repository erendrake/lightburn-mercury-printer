using System.Windows.Forms;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Sending;

namespace LaserSend;

/// <summary>
/// Sends one finished job without holding up the window, and shows how it goes in the status
/// line. <see cref="SendRunner"/> does the sending and keeps the logs. Shared by the main window
/// and the Experiments window. It does not touch either window's buttons; the caller disables
/// and enables its own.
/// </summary>
internal sealed class JobSendRunner(SendLog sendLog, ActivityLog activity, Control owner)
{
    private const string Sending = "Sending...";

    private readonly SendRunner _runner = new(sendLog, activity);

    /// <summary>Sends <paramref name="job"/> and tells <paramref name="showStatus"/> how it went.</summary>
    /// <param name="logName">What to call the job in the send log and the diary (a file name, or "Experiment 7, step 2").</param>
    /// <param name="showPercent">Called on the window's thread with how much has gone out, and with null when there is nothing more to show.</param>
    /// <param name="logFile">What the send log records as the file, when that is more than <paramref name="logName"/> (the main window records the full path). Defaults to <paramref name="logName"/>.</param>
    /// <param name="showStatus">Called on the window's thread.</param>
    /// <param name="startAfterSending">False when the person should not press Start after this send (an experiment step that only stores the job).</param>
    /// <returns>True when the job was sent.</returns>
    public async Task<bool> SendAsync(LaserSettings settings, LaserJob job, string logName, Action<string, MessageKind> showStatus,
                                  Action<int?> showPercent, string? logFile = null, bool startAfterSending = true)
    {
        showStatus(Sending, MessageKind.Neutral);

        void OnWindow(Action show)
        {
            if (!owner.IsDisposed) owner.BeginInvoke(show);
        }
        void ShowRetry(SendProgress progress) => OnWindow(() => showStatus(progress.Message, MessageKind.Warning));
        void ShowPercent(int percent) => OnWindow(() =>
        {
            // The job has started, so a "Trying again" from before no longer holds.
            if (percent == 0) showStatus(Sending, MessageKind.Neutral);
            showPercent(percent);
        });

        SendResult result = await Task.Run(() => _runner.Send(settings, job.Bytes, job.Report, logName, logFile ?? logName, ShowRetry, ShowPercent));
        showPercent(null);
        if (result.Failure is Exception failure) showStatus("Not sent: " + failure.Message, MessageKind.Error);
        else showStatus(SentStatus.Text(DateTime.Now, result.Tries, startAfterSending), MessageKind.Good);
        return result.Sent;
    }
}
