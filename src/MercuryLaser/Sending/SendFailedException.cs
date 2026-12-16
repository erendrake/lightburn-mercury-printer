namespace MercuryLaser.Sending;

/// <summary>
/// A job could not be delivered to the print server. The message is written for the
/// person at the window. The other parts say what is safe to do next and keep the
/// system's own wording for the log.
/// </summary>
public sealed class SendFailedException : IOException
{
    /// <param name="message">What happened and what to do, in plain words.</param>
    /// <param name="nothingWasSent">
    /// True when no job data had gone out. Only then is it safe to send again without
    /// looking at the laser first.
    /// </param>
    /// <param name="worthRetrying">True when waiting a moment may help (no answer, a dropped connection).</param>
    /// <param name="detail">The technical cause, for the log. Not shown to the person.</param>
    public SendFailedException(string message, bool nothingWasSent, bool worthRetrying, string detail = "",
                               Exception? inner = null)
        : base(message, inner)
    {
        NothingWasSent = nothingWasSent;
        WorthRetrying = worthRetrying;
        Detail = detail;
    }

    /// <summary>True when no job data had gone out, so nothing can have reached the laser.</summary>
    public bool NothingWasSent { get; }

    /// <summary>True when the cause may pass by itself: nothing answered, or the connection dropped.</summary>
    public bool WorthRetrying { get; }

    /// <summary>The technical cause, such as the system's own error text. For the log.</summary>
    public string Detail { get; }

    /// <summary>How many times it was tried before giving up.</summary>
    public int Tries { get; private init; } = 1;

    /// <summary>
    /// The connection failed after job data had started to go out. Part of the job may be
    /// on the laser, so this is never retried automatically.
    /// </summary>
    public static SendFailedException MayHaveArrived(string detail, Exception? inner = null) => new(
        "The connection to the print server broke while the job was going to the laser. Part of it may have " +
        "arrived. Look at the laser's panel: if the job is listed there, delete it. Then send again.",
        nothingWasSent: false, worthRetrying: false, detail, inner);

    /// <summary>The same failure, saying how long was spent trying.</summary>
    public SendFailedException After(int tries, TimeSpan took) => new(
        $"{Message} Tried {tries} times over {took.TotalSeconds:0} seconds.",
        NothingWasSent, WorthRetrying, Detail, InnerException)
    {
        Tries = tries,
    };
}
