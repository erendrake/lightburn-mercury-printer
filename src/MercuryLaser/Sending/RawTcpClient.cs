using System.Net.Sockets;

namespace MercuryLaser.Sending;

/// <summary>Plain TCP printing: connect and write the bytes. Often called port 9100 or JetDirect.</summary>
public static class RawTcpClient
{
    /// <exception cref="SendFailedException">
    /// The job was not delivered. Once the connection is open the job's bytes go straight
    /// out, so any failure after that may have left part of it on the laser.
    /// </exception>
    public static void Send(string host, int port, byte[] job)
    {
        using TcpClient client = TcpConnection.Open(host, port);
        try
        {
            NetworkStream stream = client.GetStream();
            stream.Write(job);
            stream.Flush();
            client.Client.Shutdown(SocketShutdown.Send);
        }
        catch (Exception e) when (e is IOException or SocketException)
        {
            throw SendFailedException.MayHaveArrived(e.Message, e);
        }
    }
}
