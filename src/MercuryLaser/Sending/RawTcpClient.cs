using System.Net.Sockets;

namespace MercuryLaser.Sending;

/// <summary>Plain TCP printing: connect and write the bytes. Often called port 9100 or JetDirect.</summary>
public static class RawTcpClient
{
    /// <param name="stallLimit">How long the print server may take nothing at all. <see cref="JobBytes.StallLimit"/> when left out.</param>
    /// <param name="percentSent">Told how much of the job has gone out, as <see cref="JobBytes.Write"/> describes.</param>
    /// <exception cref="SendFailedException">
    /// The job was not delivered. Once the connection is open the job's bytes go straight
    /// out, so any failure after that may have left part of it on the laser.
    /// </exception>
    public static void Send(string host, int port, byte[] job, TimeSpan? stallLimit = null,
                            Action<int>? percentSent = null)
    {
        using TcpClient client = TcpConnection.Open(host, port);
        try
        {
            JobBytes.Write(client, job, stallLimit ?? JobBytes.StallLimit, percentSent);
            client.Client.Shutdown(SocketShutdown.Send);
        }
        catch (Exception e) when (e is IOException or SocketException)
        {
            throw SendFailedException.MayHaveArrived(e.Message, e);
        }
    }
}
