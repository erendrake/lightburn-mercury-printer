namespace MercuryLaser.Sending;

/// <summary>
/// The last job one window sent, so sending the very same bytes again can be asked about
/// first. Only the last job counts: anything sent in between makes it a new send.
/// </summary>
public sealed class LastSentJob
{
    private byte[]? _bytes;
    private DateTimeOffset _when;

    /// <summary>Notes that <paramref name="job"/> was sent at <paramref name="when"/>.</summary>
    public void Remember(byte[] job, DateTimeOffset when)
    {
        _bytes = (byte[])job.Clone();
        _when = when;
    }

    /// <summary>When this same job was last sent, or null if the last job sent was different (or there was none).</summary>
    public DateTimeOffset? SentBefore(byte[] job) =>
        _bytes is not null && _bytes.AsSpan().SequenceEqual(job) ? _when : null;
}
