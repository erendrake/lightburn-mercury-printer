namespace MercuryLaser.Sending;

/// <summary>Something worth saying while a job is being sent: a try that failed and will be repeated.</summary>
/// <param name="Message">For the person at the window, in plain words.</param>
/// <param name="Detail">The technical side, for the log.</param>
public sealed record SendProgress(string Message, string Detail = "");
