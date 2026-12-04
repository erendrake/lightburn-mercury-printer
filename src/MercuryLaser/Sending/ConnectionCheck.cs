namespace MercuryLaser.Sending;

/// <summary>The outcome of checking the connection to the print server without sending a job.</summary>
/// <param name="Confirmed">
/// True only when a print server answered and accepted the queue name. False when the
/// check got as far as it could but that was not far enough to be sure.
/// </param>
/// <param name="Message">What happened, for the person at the PC.</param>
public sealed record ConnectionCheck(bool Confirmed, string Message);
