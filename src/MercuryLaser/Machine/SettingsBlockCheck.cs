namespace MercuryLaser.Machine;

/// <summary>
/// Refuses a job whose speed and power pairs do not come in full sets of 16. On 2026-12-19 a
/// job with a 17th pair was followed by one whose settings all came out one place late: the
/// laser seems to fill its 16 places in a ring that it does not start over for a new job
/// (docs/job-format.md, section 3). So one stray pair spoils the jobs after it, until the
/// laser is switched off.
/// </summary>
public static class SettingsBlockCheck
{
    /// <summary>What the person reads when a job is refused.</summary>
    public const string Refusal =
        "This job was not sent. Its speed and power settings are not in full sets of 16, and that would mix up " +
        "the settings of every job after it. Make the job again with this version of Laser Send, or tell Chris.";

    /// <summary>
    /// <see cref="Refusal"/>, or null when every unbroken run of pairs is a multiple of 16. A
    /// job with no pairs at all passes: it moves nothing along.
    /// </summary>
    public static string? Problem(byte[] job)
    {
        int speeds = 0, powers = 0;
        foreach (string command in JobCommands.Read(job).Commands)
        {
            if (command.StartsWith("VS", StringComparison.Ordinal)) speeds++;
            else if (command.StartsWith("FS", StringComparison.Ordinal)) powers++;
            else if (!Full(speeds, powers)) return Refusal;
            else speeds = powers = 0;
        }

        return Full(speeds, powers) ? null : Refusal;
    }

    private static bool Full(int speeds, int powers) => speeds == powers && speeds % MercuryMachine.Pens == 0;
}
