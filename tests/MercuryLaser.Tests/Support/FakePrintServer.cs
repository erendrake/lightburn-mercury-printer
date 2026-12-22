using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MercuryLaser.Tests.Support;

/// <summary>
/// A stand-in for the print server, listening on this machine only. It accepts one
/// connection and records what arrives. In LPD mode it plays the server's half of
/// RFC 1179: one reply byte per step, 0 for "go on".
/// </summary>
internal sealed class FakePrintServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Task _session;
    private readonly ManualResetEventSlim _disposed = new();
    private readonly TimeSpan _pausePerPiece;
    private readonly int _stallAfter;

    private FakePrintServer(bool lpd, int refuseAtStep, int hangUpAtStep = 0, TimeSpan pausePerPiece = default,
                            int stallAfter = int.MaxValue)
    {
        _pausePerPiece = pausePerPiece;
        _stallAfter = stallAfter;
        // Small, so that a slow or stalled server holds the sender up instead of the system taking it all in.
        if (pausePerPiece > TimeSpan.Zero || stallAfter < int.MaxValue) _listener.Server.ReceiveBufferSize = PieceSize;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        // Its own thread: on a busy machine a pool thread can come seconds late, and the client gives up.
        _session = Task.Factory.StartNew(() =>
        {
            if (lpd) ServeLpd(refuseAtStep, hangUpAtStep);
            else ServeRaw();
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public int Port { get; }

    /// <summary>LPD: the queue named in the first command.</summary>
    public string Queue { get; private set; } = "";

    /// <summary>LPD: the control file, as text.</summary>
    public string ControlFile { get; private set; } = "";

    /// <summary>LPD: the name announced for the data file.</summary>
    public string DataFileName { get; private set; } = "";

    /// <summary>LPD: the client opened a job and then cancelled it ("abort job") without sending a file.</summary>
    public bool JobAborted { get; private set; }

    /// <summary>The job bytes that arrived.</summary>
    public byte[] Data { get; private set; } = [];

    /// <summary>A server that accepts anything written to it, like port 9100.</summary>
    public static FakePrintServer Raw() => new(lpd: false, refuseAtStep: 0);

    /// <summary>An LPD server. <paramref name="refuseAtStep"/> makes it answer "no" at that step (1 = the queue).</summary>
    public static FakePrintServer Lpd(int refuseAtStep = 0) => new(lpd: true, refuseAtStep);

    /// <summary>
    /// An LPD server that drops the connection where it should answer at <paramref name="step"/>
    /// (1 = the queue, 5 = after the whole job has arrived), the way a box does that falls off
    /// its wireless link.
    /// </summary>
    public static FakePrintServer LpdThatHangsUpAt(int step) => new(lpd: true, refuseAtStep: 0, hangUpAtStep: step);

    /// <summary>An LPD server that takes the job slowly: a pause before every <see cref="PieceSize"/> bytes of it.</summary>
    public static FakePrintServer SlowLpd(TimeSpan pausePerPiece) =>
        new(lpd: true, refuseAtStep: 0, pausePerPiece: pausePerPiece);

    /// <summary>The same, for a server like port 9100.</summary>
    public static FakePrintServer SlowRaw(TimeSpan pausePerPiece) =>
        new(lpd: false, refuseAtStep: 0, pausePerPiece: pausePerPiece);

    /// <summary>An LPD server that takes this much of the job and then no more, without hanging up.</summary>
    public static FakePrintServer LpdThatStallsAfter(int bytes) =>
        new(lpd: true, refuseAtStep: 0, stallAfter: bytes);

    /// <summary>How much a slow server takes at a time.</summary>
    public const int PieceSize = 32 * 1024;

    /// <summary>Waits until the connection has been dealt with.</summary>
    public void WaitUntilDone()
    {
        if (!_session.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("The fake print server never finished.");
    }

    public void Dispose()
    {
        _disposed.Set();
        _listener.Stop();
    }

    private void ServeRaw()
    {
        using TcpClient client = _listener.AcceptTcpClient();
        MemoryStream received = new();
        NetworkStream stream = client.GetStream();
        byte[] piece = new byte[PieceSize];
        for (int got = stream.Read(piece); got > 0; got = stream.Read(piece))
        {
            received.Write(piece, 0, got);
            Thread.Sleep(_pausePerPiece);
        }
        Data = received.ToArray();
    }

    private void ServeLpd(int refuseAtStep, int hangUpAtStep)
    {
        using TcpClient client = _listener.AcceptTcpClient();
        NetworkStream stream = client.GetStream();
        int step = 0;

        bool Reply()
        {
            step++;
            if (step == hangUpAtStep) return false;     // say nothing; leaving closes the connection
            bool accept = step != refuseAtStep;
            stream.WriteByte(accept ? (byte)0 : (byte)1);
            return accept;
        }

        // Step 1: "\x02queue\n"
        Queue = ReadLine(stream)[1..];
        if (!Reply()) return;

        // Steps 2 and 3: "\x02<length> <name>\n", then the control file and a zero byte.
        // Or "\x01\n": the client cancels, or it just hangs up.
        string second = ReadLine(stream);
        if (second.Length == 0) return;
        if (second[0] == 1)
        {
            JobAborted = true;
            stream.WriteByte(0);
            return;
        }
        string[] control = second[1..].Split(' ');
        if (!Reply()) return;
        ControlFile = Encoding.ASCII.GetString(ReadExactly(stream, int.Parse(control[0])));
        stream.ReadByte();
        if (!Reply()) return;

        // Steps 4 and 5: "\x03<length> <name>\n", then the job and a zero byte.
        string[] data = ReadLine(stream)[1..].Split(' ');
        DataFileName = data[1];
        if (!Reply()) return;
        byte[] job = new byte[int.Parse(data[0])];
        for (int at = 0; at < job.Length; at += PieceSize)
        {
            if (at >= _stallAfter)
            {
                _disposed.Wait();       // still connected, taking nothing
                return;
            }
            Thread.Sleep(_pausePerPiece);
            stream.ReadExactly(job, at, Math.Min(PieceSize, job.Length - at));
        }
        Data = job;
        stream.ReadByte();
        Reply();
    }

    private static string ReadLine(NetworkStream stream)
    {
        StringBuilder line = new();
        for (int b = stream.ReadByte(); b != '\n' && b >= 0; b = stream.ReadByte()) line.Append((char)b);
        return line.ToString();
    }

    private static byte[] ReadExactly(NetworkStream stream, int count)
    {
        byte[] buffer = new byte[count];
        stream.ReadExactly(buffer);
        return buffer;
    }
}
