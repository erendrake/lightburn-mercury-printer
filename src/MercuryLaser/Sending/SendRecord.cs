namespace MercuryLaser.Sending;

/// <summary>One line of the send log: one attempt to send a job to the laser.</summary>
/// <param name="When">When it was tried.</param>
/// <param name="File">The drawing it was made from.</param>
/// <param name="JobHash">A fingerprint of the job's bytes. Two sends with the same one sent exactly the same job.</param>
/// <param name="JobBytes">The job's size.</param>
/// <param name="Target">Where it was sent, such as "192.168.1.43 (LPR queue PS-1A2B3C-P1)".</param>
/// <param name="Sent">True if the print server took it.</param>
/// <param name="Outcome">"Sent", or what went wrong.</param>
/// <param name="SavedJob">The name of the copy of the job kept in the log's jobs folder, if one was kept.</param>
/// <param name="Tries">How many tries it took, or how many were made before giving up.</param>
/// <param name="Seconds">How long it took, from the first try to the end.</param>
/// <param name="Detail">The technical cause of a failure, such as the system's own error text.</param>
public sealed record SendRecord(
    DateTimeOffset When, string File, string JobHash, int JobBytes, string Target, bool Sent, string Outcome,
    string? SavedJob = null, int Tries = 1, double Seconds = 0, string? Detail = null);
