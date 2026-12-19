namespace MercuryLaser.Sending;

/// <summary>How one send went, after it has been written to the logs.</summary>
/// <param name="Tries">How many tries it took.</param>
/// <param name="Failure">Why it was not sent, or null when it was. The message is written for the person.</param>
public sealed record SendResult(int Tries, Exception? Failure)
{
    public bool Sent => Failure is null;
}
