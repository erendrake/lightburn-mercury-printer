namespace MercuryLaser.Sending;

/// <summary>The status line a window shows once a job has been sent.</summary>
public static class SentStatus
{
    /// <summary>
    /// "Sent at 3:41 PM. Press Start on the laser.", with the try number when it took more
    /// than one. For a job that is sent but not run yet, it says not to press Start.
    /// </summary>
    /// <param name="at">When it was sent.</param>
    /// <param name="tries">How many tries it took.</param>
    /// <param name="startAfterSending">False when the person should not press Start this time.</param>
    public static string Text(DateTime at, int tries, bool startAfterSending = true)
    {
        string onTry = tries > 1 ? $" on try {tries}" : "";
        string next = startAfterSending ? "Press Start on the laser." : "Do not press Start this time.";
        return $"Sent at {at:t}{onTry}. {next}";
    }
}
