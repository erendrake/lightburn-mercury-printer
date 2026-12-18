using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace MercuryLaser.Tests.Support;

/// <summary>
/// Writes small PNG files for tests, independently of the decoder: the caller gives each
/// row's bytes as PNG stores them before filtering, and picks the filter for each row.
/// </summary>
internal static class PngWriter
{
    /// <param name="rows">Each row's bytes, unfiltered, as the PNG standard lays them out for the color type and depth.</param>
    /// <param name="filters">The filter (0 to 4) for each row. Null means none on every row.</param>
    public static byte[] Write(int width, int height, int bitDepth, int colorType, byte[][] rows, int[]? filters = null,
                               byte[]? palette = null, byte[]? transparency = null, bool interlaced = false)
    {
        MemoryStream png = new();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);

        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = (byte)bitDepth;
        header[9] = (byte)colorType;
        header[12] = (byte)(interlaced ? 1 : 0);
        Chunk(png, "IHDR", header);
        if (palette is not null) Chunk(png, "PLTE", palette);
        if (transparency is not null) Chunk(png, "tRNS", transparency);

        int channels = colorType switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };
        int step = Math.Max(1, channels * bitDepth / 8);
        MemoryStream raw = new();
        for (int y = 0; y < rows.Length; y++)
        {
            int filter = filters?[y] ?? 0;
            raw.WriteByte((byte)filter);
            raw.Write(Filter(rows[y], y > 0 ? rows[y - 1] : new byte[rows[y].Length], filter, step));
        }

        MemoryStream compressed = new();
        using (ZLibStream zlib = new(compressed, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(raw.ToArray());

        // Split the data over two IDAT chunks, as real encoders sometimes do.
        byte[] data = compressed.ToArray();
        int half = data.Length / 2;
        Chunk(png, "IDAT", data[..half]);
        Chunk(png, "IDAT", data[half..]);
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    /// <summary>An 8-bit gray PNG from rows of gray values.</summary>
    public static byte[] Gray(byte[][] rows) => Write(rows[0].Length, rows.Length, 8, 0, rows);

    /// <summary>An 8-bit gray PNG of one shade.</summary>
    public static byte[] Solid(int width, int height, byte gray) =>
        Gray(Enumerable.Range(0, height).Select(_ => Enumerable.Repeat(gray, width).ToArray()).ToArray());

    private static byte[] Filter(byte[] row, byte[] above, int filter, int step)
    {
        byte[] result = new byte[row.Length];
        for (int i = 0; i < row.Length; i++)
        {
            int left = i >= step ? row[i - step] : 0, up = above[i], upLeft = i >= step ? above[i - step] : 0;
            int predicted = filter switch
            {
                1 => left,
                2 => up,
                3 => (left + up) / 2,
                4 => Paeth(left, up, upLeft),
                _ => 0,
            };
            result[i] = (byte)(row[i] - predicted);
        }
        return result;
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static void Chunk(Stream png, string type, byte[] data)
    {
        byte[] length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        png.Write(length);
        byte[] typed = [.. Encoding.ASCII.GetBytes(type), .. data];
        png.Write(typed);
        byte[] crc = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(typed));
        png.Write(crc);
    }

    private static uint Crc32(byte[] bytes)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
        }
        return ~crc;
    }
}
