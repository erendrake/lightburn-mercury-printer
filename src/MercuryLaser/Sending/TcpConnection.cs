using System.Net.Sockets;

namespace MercuryLaser.Sending;

/// <summary>Opens a connection with timeouts short enough that a person is not left waiting.</summary>
internal static class TcpConnection
{
    public static TcpClient Open(string host, int port)
    {
        TcpClient client = new() { SendTimeout = 20000, ReceiveTimeout = 20000 };
        try
        {
            if (client.ConnectAsync(host, port).Wait(TimeSpan.FromSeconds(8))) return client;
        }
        catch (AggregateException e)
        {
            // Refused, no route, unknown name: say where we were going as well as why.
            client.Dispose();
            throw new IOException($"Could not reach {host} on port {port}: {e.InnerException?.Message ?? e.Message}");
        }
        client.Dispose();
        throw new IOException($"Could not reach {host} on port {port}.");
    }
}
