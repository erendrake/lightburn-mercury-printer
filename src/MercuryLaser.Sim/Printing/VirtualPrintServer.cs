using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MercuryLaser.Sim.Printing;

/// <summary>
/// Plays the TRENDnet print server: an LPR queue (RFC 1179) that takes jobs and hands them to
/// the simulated laser. It listens on this computer only (127.0.0.1), so nothing on the network
/// can reach it, and it never connects to anything.
///
/// It knows one queue name and says no to any other, so Laser Send's Check connection comes out
/// green. Whether the real box refuses a wrong name has not been seen.
/// </summary>
public sealed class VirtualPrintServer : IDisposable
{
    /// <summary>The made-up queue name Chris tests with. Not dad's, so a test setup does not pass for the real one.</summary>
    public const string DefaultQueue = "PS-12345-P1";

    /// <summary>The LPR port, which is the one Laser Send uses.</summary>
    public const int DefaultPort = 515;

    /// <summary>More than any job we make. A larger announced size is refused, not allocated.</summary>
    private const int LargestFile = 64 * 1024 * 1024;

    private const int LongestLine = 1024;
    private const int PatienceMs = 20000;

    private const byte Yes = 0;
    private const byte No = 1;

    /// <summary>Kept small, so a slow server is slow for the sender too.</summary>
    private const int PieceBytes = 8 * 1024;

    private readonly Action<byte[]> _jobArrived;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>Starts listening.</summary>
    /// <param name="port">The port, or 0 for any free one (tests).</param>
    /// <param name="jobArrived">Given each whole job, before the sender is told it arrived. Called on a background thread.</param>
    /// <exception cref="InvalidOperationException">Another program has the port.</exception>
    public VirtualPrintServer(string queue, int port, Action<byte[]> jobArrived)
    {
        Queue = queue;
        _jobArrived = jobArrived;
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Server.ReceiveBufferSize = PieceBytes;
        try
        {
            _listener.Start();
        }
        catch (SocketException e)
        {
            throw new InvalidOperationException(
                $"The virtual printer could not start: port {port} on this computer is in use or not allowed. " +
                "Close any other copy of the simulator, then switch the print server on again.", e);
        }
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = Task.Run(AcceptAsync);
    }

    public string Queue { get; }
    public int Port { get; }

    /// <summary>How fast it takes a job, in bytes per second. Null for as fast as it can.</summary>
    public int? BytesPerSecond { get; set; }

    /// <summary>
    /// Hangs up on every sender before answering, as the real box did for three hours on 2026-12-19
    /// (dad's activity.log). What got it going again is not known.
    /// </summary>
    public bool Stuck { get; set; }

    /// <summary>Stops listening and drops any job on its way in.</summary>
    public void Dispose()
    {
        if (_stopping.IsCancellationRequested) return;
        _stopping.Cancel();
        _listener.Stop();
    }

    private async Task AcceptAsync()
    {
        while (!_stopping.IsCancellationRequested)
        {
            try
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(_stopping.Token);
                _ = Task.Run(() => ServeAsync(client));
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                // One caller gave up before it was answered. The next one may be fine.
            }
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                await TalkAsync(client.GetStream());
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException or SocketException)
            {
                // The sender hung up or went quiet. What arrived so far is dropped.
            }
        }
    }

    /// <summary>One conversation. Every step is answered with one byte: 0 for "go on".</summary>
    private async Task TalkAsync(NetworkStream stream)
    {
        string opening = await ReadLineAsync(stream);
        if (Stuck) return;
        if (opening.Length == 0 || opening[0] != 2 || opening[1..] != Queue)
        {
            await AnswerAsync(stream, No);
            return;
        }
        await AnswerAsync(stream, Yes);

        while (true)
        {
            string line = await ReadLineAsync(stream);
            if (line.Length == 0) return;                               // hung up: finished
            char step = line[0];
            if (step == 1)                                              // "abort job": Check connection does this
            {
                await AnswerAsync(stream, Yes);
                return;
            }

            // 2 is the control file (who sent it), 3 the job itself. Both: "<length> <name>", the bytes, a zero.
            bool known = step is (char)2 or (char)3;
            string digits = line[1..].Split(' ')[0];
            if (!known || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int length) || length > LargestFile)
            {
                await AnswerAsync(stream, No);
                return;
            }
            await AnswerAsync(stream, Yes);

            byte[] file = new byte[length];
            await ReadAsync(stream, file);
            byte[] end = new byte[1];
            await ReadAsync(stream, end);
            if (end[0] != 0)
            {
                await AnswerAsync(stream, No);
                return;
            }
            if (step == 3) _jobArrived(file);
            await AnswerAsync(stream, Yes);
        }
    }

    private async Task AnswerAsync(NetworkStream stream, byte answer) => await stream.WriteAsync(new[] { answer }, _stopping.Token);

    /// <summary>Reads up to a line feed. Empty when the other end has hung up.</summary>
    private async Task<string> ReadLineAsync(NetworkStream stream)
    {
        StringBuilder line = new();
        byte[] one = new byte[1];
        while (line.Length < LongestLine)
        {
            if (await ReadSomeAsync(stream, one) == 0) return "";
            if (one[0] == (byte)'\n') return line.ToString();
            line.Append((char)one[0]);
        }
        throw new IOException("A command with no end.");
    }

    private async Task ReadAsync(NetworkStream stream, Memory<byte> buffer)
    {
        Stopwatch clock = Stopwatch.StartNew();
        long taken = 0;
        while (buffer.Length > 0)
        {
            int read = await ReadSomeAsync(stream, buffer[..Math.Min(buffer.Length, PieceBytes)]);
            if (BytesPerSecond is int rate)
            {
                // Held to the overall rate, so a wait that runs long is made up on the next piece.
                taken += read;
                TimeSpan early = TimeSpan.FromSeconds((double)taken / rate) - clock.Elapsed;
                if (early > TimeSpan.Zero) await Task.Delay(early, _stopping.Token);
            }
            if (read == 0) throw new IOException("The sender hung up partway.");
            buffer = buffer[read..];
        }
    }

    /// <summary>One read that gives up when nothing comes for a while, or when the server is switched off.</summary>
    private async Task<int> ReadSomeAsync(NetworkStream stream, Memory<byte> buffer)
    {
        using CancellationTokenSource patience = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
        patience.CancelAfter(PatienceMs);
        return await stream.ReadAsync(buffer, patience.Token);
    }
}
