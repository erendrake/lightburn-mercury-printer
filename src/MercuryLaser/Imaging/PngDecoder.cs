using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace MercuryLaser.Imaging;

/// <summary>
/// Reads a PNG picture into shades of gray. LightBurn keeps the pictures in its project
/// files as PNG. There is no NuGet package and System.Drawing only works on Windows,
/// so this is a small decoder of its own.
///
/// Handles every PNG color type and bit depth, and transparency (tRNS and alpha), which
/// is laid over white: a see-through pixel is not burned. Interlaced pictures are refused.
/// Color becomes gray by Rec. 601 luma, 0.299 R + 0.587 G + 0.114 B; LightBurn's own
/// formula is not known.
/// </summary>
public static class PngDecoder
{
    /// <summary>Bigger than any picture the laser's table could use at its finest resolution.</summary>
    public const long MaxPixels = 200_000_000;

    private static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <exception cref="InvalidDataException">The bytes are not a PNG this decoder can read.</exception>
    public static GrayImage Decode(byte[] png)
    {
        if (png.Length < Signature.Length + 25 || !png.AsSpan(0, Signature.Length).SequenceEqual(Signature))
            throw new InvalidDataException("The picture is not a PNG.");

        Header? header = null;
        byte[]? palette = null;
        byte[]? transparency = null;
        MemoryStream compressed = new();

        int at = Signature.Length;
        while (at + 8 <= png.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
            string type = Encoding.ASCII.GetString(png, at + 4, 4);
            if (length < 0 || at + 12L + length > png.Length) throw new InvalidDataException("The picture is cut short.");
            ReadOnlySpan<byte> data = png.AsSpan(at + 8, length);
            at += 12 + length;                                          // length, type, data, CRC

            switch (type)
            {
                case "IHDR": header = ReadHeader(data); break;
                case "PLTE": palette = data.ToArray(); break;
                case "tRNS": transparency = data.ToArray(); break;
                case "IDAT": compressed.Write(data); break;
                case "IEND": at = png.Length; break;
            }
        }

        if (header is not Header h) throw new InvalidDataException("The picture has no header.");
        if (h.ColorType == 3 && palette is null) throw new InvalidDataException("The picture's color table is missing.");

        int bitsPerPixel = h.Channels * h.BitDepth;
        int stride = (int)((h.Width * bitsPerPixel + 7) / 8);
        byte[] raw = Inflate(compressed, (stride + 1L) * h.Height);
        Unfilter(raw, stride, h.Height, Math.Max(1, bitsPerPixel / 8));

        GrayImage image = new(h.Width, h.Height);
        byte[] row = new byte[stride];
        for (int y = 0; y < h.Height; y++)
        {
            Buffer.BlockCopy(raw, y * (stride + 1) + 1, row, 0, stride);
            for (int x = 0; x < h.Width; x++) image[x, y] = GrayOf(row, x, h, palette, transparency);
        }
        return image;
    }

    /// <param name="Channels">Samples per pixel: 1 gray or palette, 2 gray and alpha, 3 RGB, 4 RGBA.</param>
    private readonly record struct Header(int Width, int Height, int BitDepth, int ColorType, int Channels);

    private static Header ReadHeader(ReadOnlySpan<byte> data)
    {
        if (data.Length < 13) throw new InvalidDataException("The picture's header is damaged.");
        int width = BinaryPrimitives.ReadInt32BigEndian(data);
        int height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
        int bitDepth = data[8], colorType = data[9], interlace = data[12];
        if (width <= 0 || height <= 0) throw new InvalidDataException("The picture has no size.");
        if ((long)width * height > MaxPixels) throw new InvalidDataException("The picture is too big to engrave.");
        if (data[10] != 0 || data[11] != 0) throw new InvalidDataException("The picture uses a kind of PNG that is not supported.");
        if (interlace != 0)
            throw new InvalidDataException("The picture is an interlaced PNG, which is not supported. Save it again without interlacing.");

        int[] allowed = colorType switch
        {
            0 => [1, 2, 4, 8, 16],
            3 => [1, 2, 4, 8],
            2 or 4 or 6 => [8, 16],
            _ => [],
        };
        if (!allowed.Contains(bitDepth)) throw new InvalidDataException("The picture uses a kind of PNG that is not supported.");
        int channels = colorType switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };
        return new Header(width, height, bitDepth, colorType, channels);
    }

    private static byte[] Inflate(MemoryStream compressed, long expected)
    {
        if (expected > int.MaxValue) throw new InvalidDataException("The picture is too big to engrave.");
        byte[] raw = new byte[expected];
        compressed.Position = 0;
        try
        {
            using ZLibStream zlib = new(compressed, CompressionMode.Decompress);
            zlib.ReadExactly(raw);
        }
        catch (Exception e) when (e is EndOfStreamException or InvalidDataException)
        {
            throw new InvalidDataException("The picture's data is damaged.", e);
        }
        return raw;
    }

    /// <summary>Undoes PNG's per-row filters in place. Each row starts with its filter byte.</summary>
    /// <param name="step">Bytes per whole pixel, at least 1: how far back "left" is.</param>
    private static void Unfilter(byte[] raw, int stride, int height, int step)
    {
        for (int y = 0; y < height; y++)
        {
            int start = y * (stride + 1);
            int filter = raw[start];
            Span<byte> row = raw.AsSpan(start + 1, stride);
            ReadOnlySpan<byte> above = y > 0 ? raw.AsSpan(start - stride, stride) : new byte[stride];

            for (int i = 0; i < stride; i++)
            {
                int left = i >= step ? row[i - step] : 0;
                int up = above[i];
                int upLeft = i >= step ? above[i - step] : 0;
                int predicted = filter switch
                {
                    0 => 0,
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, upLeft),
                    _ => throw new InvalidDataException("The picture's data is damaged."),
                };
                row[i] = (byte)(row[i] + predicted);
            }
        }
    }

    private static int Paeth(int left, int up, int upLeft)
    {
        int estimate = left + up - upLeft;
        int toLeft = Math.Abs(estimate - left), toUp = Math.Abs(estimate - up), toUpLeft = Math.Abs(estimate - upLeft);
        if (toLeft <= toUp && toLeft <= toUpLeft) return left;
        return toUp <= toUpLeft ? up : upLeft;
    }

    private static byte GrayOf(byte[] row, int x, Header h, byte[]? palette, byte[]? transparency)
    {
        double gray, alpha = 1;
        switch (h.ColorType)
        {
            case 0:
                int value = Sample(row, x, 0, h);
                gray = Scale(value, h.BitDepth);
                if (transparency is { Length: >= 2 } && value == BinaryPrimitives.ReadUInt16BigEndian(transparency)) alpha = 0;
                break;

            case 3:
                int index = Sample(row, x, 0, h);
                if (index * 3 + 2 >= palette!.Length) throw new InvalidDataException("The picture's color table is damaged.");
                gray = Luma(palette[index * 3], palette[index * 3 + 1], palette[index * 3 + 2]);
                if (transparency is not null && index < transparency.Length) alpha = transparency[index] / 255.0;
                break;

            case 4:
                gray = Scale(Sample(row, x, 0, h), h.BitDepth);
                alpha = Scale(Sample(row, x, 1, h), h.BitDepth) / 255;
                break;

            default:                                                    // 2 RGB, 6 RGBA
                int r = Sample(row, x, 0, h), g = Sample(row, x, 1, h), b = Sample(row, x, 2, h);
                gray = Luma(Scale(r, h.BitDepth), Scale(g, h.BitDepth), Scale(b, h.BitDepth));
                if (h.ColorType == 6)
                {
                    alpha = Scale(Sample(row, x, 3, h), h.BitDepth) / 255;
                }
                else if (transparency is { Length: >= 6 } && r == BinaryPrimitives.ReadUInt16BigEndian(transparency)
                         && g == BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(2))
                         && b == BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(4)))
                {
                    alpha = 0;
                }
                break;
        }
        double overWhite = gray * alpha + 255 * (1 - alpha);
        return (byte)Math.Clamp(Math.Round(overWhite), 0, 255);
    }

    /// <summary>One sample as stored: <paramref name="channel"/> of pixel <paramref name="x"/>.</summary>
    private static int Sample(byte[] row, int x, int channel, Header h)
    {
        switch (h.BitDepth)
        {
            case 8: return row[x * h.Channels + channel];
            case 16: return BinaryPrimitives.ReadUInt16BigEndian(row.AsSpan((x * h.Channels + channel) * 2));
            default:
                // 1, 2 or 4 bits, only ever one channel, packed from the top bit down.
                int bit = x * h.BitDepth;
                int shift = 8 - h.BitDepth - bit % 8;
                return (row[bit / 8] >> shift) & ((1 << h.BitDepth) - 1);
        }
    }

    /// <summary>A sample of any bit depth on the 0 to 255 scale.</summary>
    private static double Scale(int value, int bitDepth) => value * 255.0 / ((1 << bitDepth) - 1);

    private static double Luma(double r, double g, double b) => 0.299 * r + 0.587 * g + 0.114 * b;
}
