using System.Net.Sockets;
using System.Text;

namespace MercuryLaser.Sending;

/// <summary>
/// LPR / LPD printing (RFC 1179): the protocol the TRENDnet print server speaks.
/// The job is sent as a raw ("l") file so the server passes it through untouched.
/// </summary>
public static class LprClient
{
    public const int DefaultPort = 515;

    /// <summary>
    /// Asks the print server whether it knows a queue, without sending a job. It does the
    /// first step of sending (name the queue, read the one-byte answer) and then cancels
    /// with LPD's "abort job" before any file is announced, so nothing reaches the laser.
    ///
    /// This is what tells a real print server from some other machine that happens to
    /// accept connections on the same port: only a print server answers with "go on".
    /// </summary>
    /// <param name="patience">How long to wait for the answer.</param>
    public static QueueAnswer AskAboutQueue(string host, int port, string queue, TimeSpan patience)
    {
        using TcpClient client = TcpConnection.Open(host, port);
        NetworkStream stream = client.GetStream();
        stream.ReadTimeout = (int)patience.TotalMilliseconds;
        try
        {
            stream.Write(Encoding.ASCII.GetBytes($"\x02{queue}\n"));
            int reply = stream.ReadByte();              // -1 means it hung up
            if (reply < 0) return QueueAnswer.NoAnswer;
            if (reply != 0) return QueueAnswer.Refused;

            stream.Write(Encoding.ASCII.GetBytes("\x01\n"));     // abort: we only wanted the answer
            return QueueAnswer.Accepted;
        }
        catch (IOException)
        {
            return QueueAnswer.NoAnswer;                // no answer in time, or the connection was dropped
        }
    }

    public static void Send(string host, int port, string queue, byte[] job)
    {
        string me = new(Environment.MachineName.Where(char.IsLetterOrDigit).Take(31).ToArray());
        if (me.Length == 0) me = "pc";
        string id = (Environment.TickCount64 % 1000).ToString("000");
        string dataName = $"dfA{id}{me}", controlName = $"cfA{id}{me}";
        byte[] control = Encoding.ASCII.GetBytes(
            $"H{me}\nPlaser\nJMercuryTest\nl{dataName}\nU{dataName}\nNMercuryTest\n");

        using TcpClient client = TcpConnection.Open(host, port);
        NetworkStream stream = client.GetStream();

        // The server answers every step with one byte: 0 means "go on".
        void ExpectAck(string step)
        {
            int reply = stream.ReadByte();
            if (reply != 0)
            {
                throw new IOException(
                    $"The print server refused the job at \"{step}\" (reply {reply}). Check the queue name.");
            }
        }
        void Command(string text, string step)
        {
            stream.Write(Encoding.ASCII.GetBytes(text));
            ExpectAck(step);
        }

        Command($"\x02{queue}\n", "open queue");
        Command($"\x02{control.Length} {controlName}\n", "announce control file");
        stream.Write(control);
        stream.WriteByte(0);
        ExpectAck("control file");
        Command($"\x03{job.Length} {dataName}\n", "announce job");
        stream.Write(job);
        stream.WriteByte(0);
        ExpectAck("job data");
    }
}
