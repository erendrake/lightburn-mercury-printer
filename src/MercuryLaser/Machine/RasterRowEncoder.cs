using System.Text;

namespace MercuryLaser.Machine;

/// <summary>Packs one engraved row the way the laser expects it.</summary>
public static class RasterRowEncoder
{
    /// <summary>
    /// The most copies in one (count, value) pair. The old driver never writes more: it splits
    /// longer runs (seen in three captured 3D and stamp jobs). Whether the laser would take up
    /// to 255 is not known.
    /// </summary>
    public const int LongestRun = 128;

    /// <summary>
    /// One row as sent: ESC*b{n}W, then n bytes made of a 2-byte big-endian
    /// uncompressed length, (count, value) pairs, and a closing 00 00.
    /// </summary>
    public static byte[] Encode(byte[] row)
    {
        List<byte> body = [(byte)(row.Length >> 8), (byte)row.Length];
        for (int i = 0; i < row.Length;)
        {
            int run = 1;
            while (i + run < row.Length && row[i + run] == row[i] && run < LongestRun) run++;
            body.Add((byte)run);
            body.Add(row[i]);
            i += run;
        }
        body.Add(0);
        body.Add(0);

        byte[] head = Encoding.Latin1.GetBytes($"\x1b*b{body.Count}W");
        return [.. head, .. body];
    }

    /// <summary>
    /// The same row as the head sees it travelling right to left: byte order reversed
    /// and the bits in each byte reversed.
    /// </summary>
    public static byte[] Mirror(byte[] row)
    {
        byte[] mirrored = new byte[row.Length];
        for (int i = 0; i < row.Length; i++)
        {
            byte b = row[row.Length - 1 - i], flipped = 0;
            for (int bit = 0; bit < 8; bit++)
                if ((b & (1 << bit)) != 0) flipped |= (byte)(0x80 >> bit);
            mirrored[i] = flipped;
        }
        return mirrored;
    }
}
