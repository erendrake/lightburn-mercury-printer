using MercuryLaser.Configuration;

namespace MercuryLaser.Sending;

/// <summary>The words every window uses when the settings cannot reach the laser yet.</summary>
public static class SendReadiness
{
    /// <summary>
    /// The status line for settings that cannot send, or null when they can. Looks only at
    /// the settings, never at the network.
    /// </summary>
    public static string? NotReadyStatus(LaserSettings settings) =>
        JobSender.WhyNotReady(settings) is string reason ? $"Not ready to send. {reason} Click Settings." : null;
}
