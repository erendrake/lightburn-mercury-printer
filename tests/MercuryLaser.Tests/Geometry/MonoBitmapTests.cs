using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Geometry;

public class MonoBitmapTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    [InlineData(20, 3)]
    public void Stride_is_the_width_rounded_up_to_whole_bytes(int width, int stride)
    {
        MonoBitmap bitmap = new(width, 2);

        Assert.Equal(stride, bitmap.Stride);
        Assert.Equal(stride * 2, bitmap.Bits.Length);
    }

    [Fact]
    public void The_leftmost_pixel_is_the_top_bit_of_the_first_byte()
    {
        MonoBitmap bitmap = new(16, 1);
        bitmap.Set(0, 0);
        bitmap.Set(9, 0);

        Assert.Equal(new byte[] { 0x80, 0x40 }, bitmap.Bits);
        Assert.True(bitmap[0, 0]);
        Assert.False(bitmap[1, 0]);
        Assert.True(bitmap[9, 0]);
    }

    [Fact]
    public void SetRun_sets_both_ends()
    {
        MonoBitmap bitmap = new(16, 2);
        bitmap.SetRun(y: 1, fromX: 6, toX: 9);

        Assert.Equal(new byte[] { 0x00, 0x00, 0x03, 0xC0 }, bitmap.Bits);
    }

    [Fact]
    public void Solid_sets_every_pixel_and_leaves_the_spare_bits_clear()
    {
        MonoBitmap bitmap = MonoBitmap.Solid(12, 2);

        Assert.Equal(new byte[] { 0xFF, 0xF0, 0xFF, 0xF0 }, bitmap.Bits);
    }

    [Fact]
    public void Row_returns_one_rows_bytes()
    {
        MonoBitmap bitmap = new(8, 3);
        bitmap.Set(7, 1);

        Assert.Equal(new byte[] { 0x01 }, bitmap.Row(1).ToArray());
        Assert.Equal(new byte[] { 0x00 }, bitmap.Row(2).ToArray());
    }

    [Fact]
    public void A_bitmap_must_have_a_size()
    {
        Assert.Throws<ArgumentException>(() => new MonoBitmap(0, 5));
    }
}
