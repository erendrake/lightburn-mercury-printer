using System.Net.Sockets;
using MercuryLaser.Configuration;

namespace MercuryLaser.Sending;

/// <summary>Sends a finished job to the laser's print server, the way the settings say.</summary>
public static class JobSender
{
    public static void Send(LaserSettings settings, byte[] job)
    {
        switch (settings.SendMethod.ToLowerInvariant())
        {
            case "lpr":
                if (settings.LprQueue.Contains("XXXXXX"))
                {
                    throw new InvalidOperationException(
                        "The print server's queue name has not been set yet. Set it under Settings in Laser Send, " +
                        $"or as lprQueue in {LaserSettings.FileName}.");
                }
                LprClient.Send(settings.Host, settings.LprPort, settings.LprQueue, job);
                break;

            case "raw":
                RawTcpClient.Send(settings.Host, settings.RawPort, job);
                break;

            default:
                throw new InvalidOperationException("sendMethod must be \"lpr\" or \"raw\".");
        }
    }

    /// <summary>
    /// Tries to reach the print server without sending it anything: it connects and hangs
    /// up. Returns a sentence saying so. Throws <see cref="IOException"/> if nothing answers.
    /// This shows the address and port are right. It cannot show that the queue name is.
    /// </summary>
    public static string CheckConnection(LaserSettings settings)
    {
        int port = settings.SendMethod.ToLowerInvariant() switch
        {
            "lpr" => settings.LprPort,
            "raw" => settings.RawPort,
            _ => throw new InvalidOperationException("sendMethod must be \"lpr\" or \"raw\"."),
        };
        using TcpClient connection = TcpConnection.Open(settings.Host, port);
        return $"Reached {settings.Host} on port {port}. Nothing was sent to the laser.";
    }

    /// <summary>Where a job would go, in words: "LPR queue PS-123456-P1" or "raw port 9100".</summary>
    public static string Describe(LaserSettings settings) =>
        settings.SendMethod.ToLowerInvariant() == "lpr"
            ? $"LPR queue {settings.LprQueue}"
            : $"raw port {settings.RawPort}";
}
