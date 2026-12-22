using System.Diagnostics;
using System.Net.Sockets;
using MercuryLaser.Configuration;
using MercuryLaser.Machine;

namespace MercuryLaser.Sending;

/// <summary>Sends a finished job to the laser's print server, the way the settings say.</summary>
public static class JobSender
{
    /// <summary>How long <see cref="CheckConnection"/> waits for the print server to answer.</summary>
    public static readonly TimeSpan DefaultPatience = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Why a job cannot be sent with these settings, in one sentence, or null if it can.
    /// This looks only at the settings (is there an address, has the placeholder queue name
    /// been replaced). It does not touch the network, so it cannot tell that a queue name
    /// is wrong, only that it is missing.
    /// </summary>
    public static string? WhyNotReady(LaserSettings settings) => Problem(settings)?.Cause;

    /// <summary>
    /// Sends the job. If the print server cannot be reached, or drops the connection before
    /// any of the job has gone out, it waits and tries again, as <paramref name="plan"/>
    /// says. It never tries again once job data has started to go out: part of the job may
    /// be on the laser, and a second copy on top of it is worse than stopping.
    /// </summary>
    /// <param name="progress">Told about each try that failed and will be repeated.</param>
    /// <param name="plan">How patient to be. <see cref="RetryPlan.Default"/> when left out.</param>
    /// <param name="percentSent">Told how much of the job has gone out, as <see cref="JobBytes.Write"/> describes.</param>
    /// <exception cref="SendFailedException">The job was not delivered. The message says what to do.</exception>
    /// <exception cref="InvalidOperationException">The settings are not ready, the job would upset later ones (<see cref="SettingsBlockCheck"/>), or it works at power 0 (<see cref="ZeroPowerCheck"/>).</exception>
    public static SendOutcome Send(LaserSettings settings, byte[] job, Action<SendProgress>? progress = null,
                                   RetryPlan? plan = null, Action<int>? percentSent = null) =>
        Send(settings, job, progress, plan ?? RetryPlan.Default, (to, bytes) => SendOnce(to, bytes, percentSent));

    /// <summary>The same, with the one-try send passed in, so tests can make it fail on purpose.</summary>
    internal static SendOutcome Send(LaserSettings settings, byte[] job, Action<SendProgress>? progress,
                                     RetryPlan plan, Action<LaserSettings, byte[]> sendOnce)
    {
        if (Problem(settings) is (string cause, string fix))
            throw new InvalidOperationException(fix.Length > 0 ? $"{cause} {fix}" : cause);
        if ((SettingsBlockCheck.Problem(job) ?? ZeroPowerCheck.Problem(job)) is string refusal) throw new InvalidOperationException(refusal);

        Stopwatch clock = Stopwatch.StartNew();
        int tries = plan.Waits.Count + 1;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                sendOnce(settings, job);
                return new SendOutcome(attempt, clock.Elapsed);
            }
            catch (SendFailedException e) when (e.NothingWasSent && e.WorthRetrying && attempt < tries)
            {
                TimeSpan wait = plan.Waits[attempt - 1];
                progress?.Invoke(new SendProgress(
                    $"No answer from the print server at {settings.Host} yet. Trying again in " +
                    $"{wait.TotalSeconds:0} seconds (try {attempt + 1} of {tries}).",
                    $"try {attempt} of {tries} failed after {clock.Elapsed.TotalSeconds:0.0} s: {e.Message} [{e.Detail}]"));
                plan.Pause(wait);
            }
            catch (SendFailedException e) when (attempt > 1)
            {
                throw e.After(attempt, clock.Elapsed);
            }
        }
    }

    private static void SendOnce(LaserSettings settings, byte[] job, Action<int>? percentSent)
    {
        if (settings.SendMethod == SendMethod.Lpr)
            LprClient.Send(settings.Host, settings.LprPort, settings.LprQueue, job, percentSent: percentSent);
        else
            RawTcpClient.Send(settings.Host, settings.RawPort, job, percentSent: percentSent);
    }

    /// <summary>What stops a job being sent, and where to fix it. Null when nothing does.</summary>
    private static (string Cause, string Fix)? Problem(LaserSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Host))
        {
            return ("The laser's address has not been set yet.",
                    $"Set it under Settings in Laser Send, or as host in {LaserSettings.FileName}.");
        }
        if (settings.SendMethod == SendMethod.Lpr && !QueueNameIsSet(settings))
        {
            return ("The print server's queue name has not been set yet.",
                    $"Set it under Settings in Laser Send, or as lprQueue in {LaserSettings.FileName}.");
        }
        return null;
    }

    /// <summary>A queue name no print server has. Used to find out whether a machine checks names at all.</summary>
    public const string MadeUpQueueName = "LaserSend-no-such-queue";

    /// <summary>
    /// Checks the way to the laser without sending a job.
    ///
    /// LPR, in up to three steps, stopping as soon as the answer is clear:
    ///  1. Name the queue and read the answer (<see cref="LprClient.AskAboutQueue"/>). No
    ///     answer, or "no", fails the check.
    ///  2. Ask the same about a made-up queue name. A machine that says "no" to that and
    ///     "yes" to ours really knows our queue: confirmed.
    ///  3. If it says "yes" to the made-up name too, its "yes" means nothing (some machines
    ///     accept any name; a Windows PC with a print service did, on Chris's network). Then
    ///     look for our queue name on the machine's own web pages. Found: confirmed.
    ///     Not found: not confirmed, and the message says why.
    /// Raw: there is nothing to ask, so all this can say is that the port accepts connections.
    ///
    /// Throws <see cref="IOException"/> when the check fails outright; the message says how.
    /// </summary>
    /// <param name="patience">How long to wait for each answer.</param>
    /// <param name="namesOnItsPages">
    /// Given an address, the queue names shown on that machine's web pages. Left out, the
    /// real pages are read with <see cref="QueueNameFinder"/>. Tests pass their own.
    /// </param>
    public static ConnectionCheck CheckConnection(LaserSettings settings, TimeSpan? patience = null,
                                                  Func<string, IReadOnlyList<string>>? namesOnItsPages = null)
    {
        string host = settings.Host;
        TimeSpan wait = patience ?? DefaultPatience;
        if (settings.SendMethod == SendMethod.Raw)
        {
            using TcpClient connection = TcpConnection.Open(host, settings.RawPort);
            return new ConnectionCheck(false,
                $"Something answers at {host} on port {settings.RawPort}. With Raw there is no way to check " +
                "that it is the laser's print server without sending a job.");
        }
        if (!QueueNameIsSet(settings))
        {
            using TcpClient connection = TcpConnection.Open(host, settings.LprPort);
            return new ConnectionCheck(false,
                $"Something answers at {host} on port {settings.LprPort}, but the queue name is not set, " +
                "so it could not be checked that this is the laser's print server.");
        }

        string queue = settings.LprQueue;
        switch (LprClient.AskAboutQueue(host, settings.LprPort, queue, wait))
        {
            case QueueAnswer.Refused:
                throw new IOException(
                    $"Something at {host} answered, but it did not accept the queue name {queue}. " +
                    "Check the queue name first (capital letters matter), then the address.");
            case QueueAnswer.NoAnswer:
                throw new IOException(
                    $"Something at {host} takes connections on port {settings.LprPort}, but it does not answer like a " +
                    "print server. This is probably a different machine. Check the address.");
        }

        // It said yes. Does it say yes to anything?
        if (LprClient.AskAboutQueue(host, settings.LprPort, MadeUpQueueName, wait) != QueueAnswer.Accepted)
        {
            return new ConnectionCheck(true,
                $"The print server at {host} answered and knows the queue {queue}. Nothing was sent to the laser.");
        }

        IReadOnlyList<string> shown = (namesOnItsPages ?? NamesOnPagesOf)(host);
        if (shown.Contains(queue, StringComparer.Ordinal))
        {
            return new ConnectionCheck(true,
                $"The print server at {host} answered, and its own page shows the queue {queue}. Nothing was sent to the laser.");
        }
        string pages = shown.Count > 0
            ? $"Its own page shows {string.Join(", ", shown)} instead."
            : $"Its own page does not show {queue} either.";
        return new ConnectionCheck(false,
            $"Something at {host} takes print jobs, but it accepts any queue name, even a made-up one, so that proves " +
            $"nothing. {pages} This may not be the laser's print server. Check the address and the queue name.");
    }

    /// <summary>The queue names on a machine's web pages, or none if its pages cannot be read.</summary>
    private static IReadOnlyList<string> NamesOnPagesOf(string host)
    {
        try
        {
            using QueueNameFinder finder = new();
            return finder.Find(host);
        }
        catch (Exception e) when (e is IOException or UriFormatException)
        {
            return [];
        }
    }

    private static bool QueueNameIsSet(LaserSettings settings) =>
        !string.IsNullOrWhiteSpace(settings.LprQueue) && !settings.LprQueue.Contains(LaserSettings.UnsetQueueMark);

    /// <summary>Where a job would go, with the address, for the logs: "192.168.1.43 (LPR queue PS-123456-P1)".</summary>
    public static string Target(LaserSettings settings) => $"{settings.Host} ({Describe(settings)})";

    /// <summary>Where a job would go, in words: "LPR queue PS-123456-P1" or "raw port 9100".</summary>
    public static string Describe(LaserSettings settings) =>
        settings.SendMethod == SendMethod.Lpr
            ? $"LPR queue {settings.LprQueue}"
            : $"raw port {settings.RawPort}";
}
