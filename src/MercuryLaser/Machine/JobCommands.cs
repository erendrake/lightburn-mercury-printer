using System.Globalization;
using System.Text;

namespace MercuryLaser.Machine;

/// <summary>
/// A finished job's plain commands (<c>VS100</c>, <c>SP2</c>, <c>PU</c>), in order, without the
/// semicolons. The job's name, the escape sequences and the contents of engraved rows are left
/// out, so bytes in a row or a name that happen to look like a command are never taken for one.
/// </summary>
/// <param name="Commands">The commands, in the order they are sent.</param>
/// <param name="UnreadableRow">
/// True when a row's length cannot be read or runs past the end of the job. Reading stops there,
/// since where the row ends is not known.
/// </param>
public sealed record JobCommands(IReadOnlyList<string> Commands, bool UnreadableRow)
{
    private const byte Esc = 0x1B;

    /// <summary>Reads a job's bytes. Never throws: what cannot be read is left out or flagged.</summary>
    public static JobCommands Read(byte[] job)
    {
        List<string> commands = new();
        int i = 0;
        while (i < job.Length)
        {
            if (job[i] == Esc)
            {
                if (IsRow(job, i, out int payloadStart, out int? length))
                {
                    if (length is not int bytes || bytes > job.Length - payloadStart) return new JobCommands(commands, true);
                    i = payloadStart + bytes;
                }
                else if (i + 2 < job.Length && job[i + 1] == (byte)'%' && job[i + 2] == (byte)'N')
                {
                    int end = Array.IndexOf(job, Esc, i + 1);
                    i = end < 0 ? job.Length : end;
                }
                else
                {
                    int end = Array.IndexOf(job, (byte)';', i);
                    i = end < 0 ? job.Length : end + 1;
                }

                continue;
            }

            int semicolon = Array.IndexOf(job, (byte)';', i);
            if (semicolon < 0) break;
            commands.Add(Encoding.Latin1.GetString(job, i, semicolon - i));
            i = semicolon + 1;
        }

        return new JobCommands(commands, false);
    }

    /// <summary>
    /// True when an <c>ESC*b&lt;n&gt;W</c> row starts at <paramref name="i"/>. <paramref name="length"/>
    /// is its byte count, or null when the digits do not read as a number (too many of them).
    /// </summary>
    private static bool IsRow(byte[] job, int i, out int payloadStart, out int? length)
    {
        payloadStart = 0;
        length = null;
        if (i + 2 >= job.Length || job[i + 1] != (byte)'*' || job[i + 2] != (byte)'b') return false;
        int k = i + 3;
        while (k < job.Length && job[k] >= (byte)'0' && job[k] <= (byte)'9') k++;
        if (k == i + 3 || k >= job.Length || job[k] != (byte)'W') return false;
        length = int.TryParse(Encoding.Latin1.GetString(job, i + 3, k - i - 3), NumberStyles.None, CultureInfo.InvariantCulture, out int count)
            ? count
            : null;
        payloadStart = k + 1;
        return true;
    }
}
