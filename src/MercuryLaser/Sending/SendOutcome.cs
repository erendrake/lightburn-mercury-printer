namespace MercuryLaser.Sending;

/// <summary>How a successful send went.</summary>
/// <param name="Tries">How many tries it took. 1 when the first one worked.</param>
/// <param name="Took">From the first try to the print server taking the job.</param>
public sealed record SendOutcome(int Tries, TimeSpan Took);
