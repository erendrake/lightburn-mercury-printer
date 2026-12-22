using System.Net.Sockets;

namespace MercuryLaser.Sending;

/// <summary>
/// Writes a job's own bytes to the print server, a piece at a time. The time limit is on each
/// piece, not on the whole job: a slow print server may take as long as it needs, and one that
/// has stopped taking anything ends the send.
/// </summary>
internal static class JobBytes
{
    /// <summary>How long the print server may take nothing at all before the send is given up.</summary>
    public static readonly TimeSpan StallLimit = TimeSpan.FromSeconds(20);

    /// <summary>How much is written at a time.</summary>
    private const int PieceSize = 16 * 1024;

    /// <summary>
    /// How much Windows may hold for us. Left to itself it swallows a whole large job at once,
    /// and all the waiting then falls on the one write or read that comes after it. Kept small,
    /// each write waits for the print server, and little is left to deliver at the end.
    /// </summary>
    private const int SendBufferSize = 64 * 1024;

    /// <param name="stallLimit">How long each piece may take.</param>
    /// <param name="percentSent">
    /// Told each time the percentage gone out changes. It starts at 0 and stops at 99: the job
    /// is not done until the print server has the end of it too, and only the caller knows that.
    /// </param>
    /// <exception cref="IOException">The print server stopped taking the job, or the connection dropped. The message says how far it got.</exception>
    public static void Write(TcpClient client, byte[] job, TimeSpan stallLimit, Action<int>? percentSent = null)
    {
        client.SendBufferSize = SendBufferSize;
        NetworkStream stream = client.GetStream();
        stream.WriteTimeout = (int)stallLimit.TotalMilliseconds;
        int written = 0, shown = 0;
        percentSent?.Invoke(shown);
        try
        {
            while (written < job.Length)
            {
                int size = Math.Min(PieceSize, job.Length - written);
                stream.Write(job, written, size);
                written += size;
                int percent = Math.Min(99, (int)(100L * written / job.Length));
                if (percent == shown) continue;
                shown = percent;
                percentSent?.Invoke(percent);
            }
        }
        catch (IOException e)
        {
            throw new IOException($"{e.Message} after {written:N0} of {job.Length:N0} bytes", e);
        }
    }
}
