using System.Globalization;

namespace MercuryLaser.Machine;

/// <summary>
/// Refuses a job that works with a setting at power 0. Power 0 does not turn the laser off: on
/// 2026-12-21 an outline sent at power 0 came out about as dark as the line burned before it
/// (docs/testing.md, experiment 3). It looks as if the laser ignores the 0 and keeps the power
/// that place had. Settings at 0 that no work selects are fine: every job fills its unused places
/// with them.
/// </summary>
public static class ZeroPowerCheck
{
    /// <summary>What the person reads when a finished job is refused.</summary>
    public const string Refusal =
        "This job was not sent. Part of it is set to power 0, and the laser burns there anyway. " +
        "Make the job again with this version of Laser Send, or tell Chris.";

    /// <summary>
    /// <see cref="Refusal"/>, or null when every setting the job selects has a power above 0. A
    /// setting that cannot be found or read is not this check's business and passes.
    /// </summary>
    public static string? Problem(byte[] job)
    {
        List<int?> powers = [], incoming = [];
        foreach (string command in JobCommands.Read(job).Commands)
        {
            if (command.StartsWith("VS", StringComparison.Ordinal)) continue;
            if (command.StartsWith("FS", StringComparison.Ordinal))
            {
                incoming.Add(Number(command));
                continue;
            }

            if (incoming.Count > 0)
            {
                powers = incoming;                                      // a new full set takes the place of the last
                incoming = [];
            }

            if (command.StartsWith("SP", StringComparison.Ordinal) && Number(command) is int pen &&
                pen >= 1 && pen <= powers.Count && powers[pen - 1] == 0)
            {
                return Refusal;
            }
        }

        return null;
    }

    private static int? Number(string command) =>
        int.TryParse(command.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : null;
}
