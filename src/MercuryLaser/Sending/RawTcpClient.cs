using System.Net.Sockets;

namespace MercuryLaser.Sending;

/// <summary>Plain TCP printing: connect and write the bytes. Often called port 9100 or JetDirect.</summary>
public static class RawTcpClient
{
    public static void Send(string host, int port, byte[] job)
    {
        using TcpClient client = TcpConnection.Open(host, port);
        NetworkStream stream = client.GetStream();
        stream.Write(job);
        stream.Flush();
        client.Client.Shutdown(SocketShutdown.Send);
    }
}
