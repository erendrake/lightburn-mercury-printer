using System.Text;
using MercuryLaser.Machine;

namespace MercuryLaser.Tests.Machine;

public class RasterRowEncoderTests
{
    // The worked example in docs/job-format.md, taken from the real job: a 500 px bar in a
    // 104-byte row. 18 blank bytes, 62 full bytes, one half byte, 23 blank bytes.
    private static byte[] BarRow()
    {
        byte[] row = new byte[104];
        Array.Fill(row, (byte)0xFF, 18, 62);
        row[80] = 0xF0;
        return row;
    }

    private static byte[] Sent(string header, params byte[] payload) => [.. Encoding.Latin1.GetBytes(header), .. payload];

    [Fact]
    public void Encode_matches_the_left_to_right_row_from_the_real_job()
    {
        byte[] expected = Sent("\x1b*b12W", 0x00, 0x68, 0x12, 0x00, 0x3E, 0xFF, 0x01, 0xF0, 0x17, 0x00, 0x00, 0x00);

        Assert.Equal(expected, RasterRowEncoder.Encode(BarRow()));
    }

    [Fact]
    public void Mirror_then_encode_matches_the_right_to_left_row_from_the_real_job()
    {
        byte[] expected = Sent("\x1b*b12W", 0x00, 0x68, 0x17, 0x00, 0x01, 0x0F, 0x3E, 0xFF, 0x12, 0x00, 0x00, 0x00);

        Assert.Equal(expected, RasterRowEncoder.Encode(RasterRowEncoder.Mirror(BarRow())));
    }

    [Fact]
    public void Encode_splits_runs_longer_than_128_as_the_old_driver_does()
    {
        byte[] row = new byte[300];
        Array.Fill(row, (byte)0xAA);

        byte[] expected = Sent("\x1b*b10W", 0x01, 0x2C, 128, 0xAA, 128, 0xAA, 44, 0xAA, 0x00, 0x00);

        Assert.Equal(expected, RasterRowEncoder.Encode(row));
    }

    [Fact]
    public void Encode_writes_one_pair_per_byte_when_nothing_repeats()
    {
        byte[] expected = Sent("\x1b*b10W", 0x00, 0x03, 1, 0x01, 1, 0x02, 1, 0x03, 0x00, 0x00);

        Assert.Equal(expected, RasterRowEncoder.Encode([0x01, 0x02, 0x03]));
    }

    [Fact]
    public void Mirror_reverses_byte_order_and_bit_order()
    {
        Assert.Equal(new byte[] { 0x00, 0xC0, 0x01 }, RasterRowEncoder.Mirror([0x80, 0x03, 0x00]));
    }

    [Fact]
    public void Mirror_twice_gives_the_original_row()
    {
        byte[] row = [0x12, 0x00, 0xFF, 0x81, 0x7E];

        Assert.Equal(row, RasterRowEncoder.Mirror(RasterRowEncoder.Mirror(row)));
    }
}
