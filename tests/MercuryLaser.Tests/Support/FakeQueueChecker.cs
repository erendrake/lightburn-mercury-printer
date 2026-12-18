using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MercuryLaser.Tests.Support;

/// <summary>
/// A stand-in for a machine that speaks the first step of LPD, listening on this machine
/// only. Unlike <see cref="FakePrintServer"/> it takes any number of connections. For each
/// it reads the queue name, answers yes or no as it was told to, and notes whether the
/// client then cancelled. Nothing else is accepted, so a job could never arrive here.
/// </summary>
internal sealed class FakeQueueChecker : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Func<string, bool> _knowsQueue;
    private readonly Task _serving;

    private FakeQueueChecker(Func<string, bool> knowsQueue)
    {
        _knowsQueue = knowsQueue;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        // Its own thread: on a busy machine a pool thread can come seconds late, and the client gives up.
        _serving = Task.Factory.StartNew(Serve, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public int Port { get; }

    /// <summary>Every queue name asked about, in order.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>How many of those conversations ended with the client cancelling ("abort job").</summary>
    public int Aborted { get; private set; }

    /// <summary>Any bytes that arrived beyond a queue name and a cancel. Must stay empty.</summary>
    public List<byte> Unexpected { get; } = [];

    /// <summary>A print server that knows exactly these queues, like a real one.</summary>
    public static FakeQueueChecker Knowing(params string[] queues) => new(queues.Contains);

    /// <summary>A machine that says yes to any queue name at all.</summary>
    public static FakeQueueChecker AcceptingAnything() => new(_ => true);

    public void Dispose()
    {
        _listener.Stop();
        _serving.Wait(TimeSpan.FromSeconds(5));
    }

    private void Serve()
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = _listener.AcceptTcpClient();
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException)
            {
                return;         // stopped
            }
            using (client)
            {
                try
                {
                    Talk(client.GetStream());
                }
                catch (IOException)
                {
                    // The client went away mid-sentence. Next, please.
                }
            }
        }
    }

    private void Talk(NetworkStream stream)
    {
        string first = ReadLine(stream);
        if (first.Length == 0 || first[0] != 2) return;
        string queue = first[1..];
        bool known = _knowsQueue(queue);
        lock (Asked) Asked.Add(queue);
        stream.WriteByte(known ? (byte)0 : (byte)1);
        if (!known) return;

        string second = ReadLine(stream);
        if (second.Length == 1 && second[0] == 1)
        {
            Aborted++;
            stream.WriteByte(0);
        }
        else if (second.Length > 0)
        {
            Unexpected.AddRange(Encoding.Latin1.GetBytes(second));
        }
    }

    private static string ReadLine(NetworkStream stream)
    {
        StringBuilder line = new();
        for (int b = stream.ReadByte(); b != '\n' && b >= 0; b = stream.ReadByte()) line.Append((char)b);
        return line.ToString();
    }
}
