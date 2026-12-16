namespace MercuryLaser.Sending;

/// <summary>
/// How patient to be when the print server does not answer: how long to wait before each
/// further try. The print server is an old box on a wireless link and has been seen to
/// drop off the network for about a minute and come back by itself.
/// </summary>
/// <param name="Waits">The wait before the second try, the third, and so on. Empty means try once.</param>
public sealed record RetryPlan(IReadOnlyList<TimeSpan> Waits)
{
    /// <summary>
    /// Four tries. With the 8 seconds each try waits for an answer, that is up to about
    /// 50 seconds in all: long enough for a dropout, short enough to sit through.
    /// </summary>
    public static RetryPlan Default { get; } =
        new([TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(12)]);

    /// <summary>Try once and report what happened.</summary>
    public static RetryPlan Once { get; } = new([]);

    /// <summary>How the wait is done. Tests replace it so they do not really wait.</summary>
    public Action<TimeSpan> Pause { get; init; } = Thread.Sleep;
}
