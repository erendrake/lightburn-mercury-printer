using System.Net.Sockets;
using System.Text;

namespace MercuryLaser.Sending;

/// <summary>
/// LPR / LPD printing (RFC 1179): the protocol the TRENDnet print server speaks.
/// The job is sent as a raw ("l") file so the server passes it through untouched.
/// </summary>
public static class LprClient
{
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

    /// <param name="stallLimit">How long the print server may take nothing at all. <see cref="JobBytes.StallLimit"/> when left out.</param>
    /// <param name="percentSent">Told how much of the job has gone out, as <see cref="JobBytes.Write"/> describes.</param>
    /// <exception cref="SendFailedException">
    /// The job was not delivered. The exception says whether any of it had gone out, which
    /// decides whether sending again is safe.
    /// </exception>
    public static void Send(string host, int port, string queue, byte[] job, TimeSpan? stallLimit = null,
                            Action<int>? percentSent = null)
    {
        string me = new(Environment.MachineName.Where(char.IsLetterOrDigit).Take(31).ToArray());
        if (me.Length == 0) me = "pc";
        string id = (Environment.TickCount64 % 1000).ToString("000");
        string dataName = $"dfA{id}{me}", controlName = $"cfA{id}{me}";
        byte[] control = Encoding.ASCII.GetBytes(
            $"H{me}\nPlaser\nJMercuryTest\nl{dataName}\nU{dataName}\nNMercuryTest\n");

        using TcpClient client = TcpConnection.Open(host, port);
        NetworkStream stream = client.GetStream();

        // Until the job's own bytes start to go out, nothing can have reached the laser and
        // trying again is safe. After that it is not: the print server passes bytes on as
        // they arrive.
        bool jobStarted = false;
        string step = "connect";

        // The server answers every step with one byte: 0 means "go on". -1 means it hung up.
        void ExpectAck()
        {
            int reply = stream.ReadByte();
            if (reply == 0) return;
            if (jobStarted) throw SendFailedException.MayHaveArrived($"reply {reply} at \"{step}\"");
            if (reply < 0)
            {
                throw new SendFailedException(
                    $"The print server at {host} hung up before the job was sent. Nothing reached the laser.",
                    nothingWasSent: true, worthRetrying: true, detail: $"connection closed at \"{step}\"");
            }
            throw new SendFailedException(
                $"The print server refused the job at \"{step}\" (reply {reply}). Check the queue name.",
                nothingWasSent: true, worthRetrying: false, detail: $"reply {reply} at \"{step}\"");
        }
        void Command(string text, string name)
        {
            step = name;
            stream.Write(Encoding.ASCII.GetBytes(text));
            ExpectAck();
        }

        try
        {
            Command($"\x02{queue}\n", "open queue");
            Command($"\x02{control.Length} {controlName}\n", "announce control file");
            step = "control file";
            stream.Write(control);
            stream.WriteByte(0);
            ExpectAck();
            Command($"\x03{job.Length} {dataName}\n", "announce job");
            step = "job data";
            jobStarted = true;
            JobBytes.Write(client, job, stallLimit ?? JobBytes.StallLimit, percentSent);
            step = "after the job";
            stream.WriteByte(0);
            ExpectAck();
        }
        catch (IOException e) when (e is not SendFailedException)
        {
            // No answer in time, or the connection dropped.
            string detail = $"{e.Message} at \"{step}\"";
            if (jobStarted) throw SendFailedException.MayHaveArrived(detail, e);
            throw new SendFailedException(
                $"The connection to the print server at {host} was lost before the job was sent. Nothing reached the laser.",
                nothingWasSent: true, worthRetrying: true, detail, e);
        }
    }
}
