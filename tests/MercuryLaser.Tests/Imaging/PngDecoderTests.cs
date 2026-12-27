using MercuryLaser.Imaging;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Imaging;

public class PngDecoderTests
{
    private static readonly byte[][] Ramp =
    [
        [0, 40, 80, 120, 160],
        [10, 50, 90, 130, 170],
        [255, 200, 100, 30, 0],
        [7, 7, 7, 250, 250],
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Each_row_filter_is_undone(int filter)
    {
        byte[] png = PngWriter.Write(5, 4, 8, 0, Ramp, filters: [filter, filter, filter, filter]);

        GrayImage image = PngDecoder.Decode(png);

        Assert.Equal(5, image.Width);
        Assert.Equal(4, image.Height);
        Assert.Equal(Ramp.SelectMany(r => r).ToArray(), image.Pixels);
    }

    [Fact]
    public void Filters_can_change_from_row_to_row()
    {
        byte[] png = PngWriter.Write(5, 4, 8, 0, Ramp, filters: [4, 3, 2, 1]);

        Assert.Equal(Ramp.SelectMany(r => r).ToArray(), PngDecoder.Decode(png).Pixels);
    }

    [Fact]
    public void Color_becomes_gray_by_luma()
    {
        byte[][] rows = [[255, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 255]];

        GrayImage image = PngDecoder.Decode(PngWriter.Write(4, 1, 8, 2, rows, filters: [1]));

        Assert.Equal([76, 150, 29, 255], image.Pixels);              // 0.299, 0.587, 0.114 of 255
    }

    [Fact]
    public void Transparent_pixels_count_as_white_and_half_transparent_as_halfway()
    {
        byte[][] rows = [[0, 0, 0, 255, 0, 0, 0, 0, 0, 0, 0, 128]];   // black: opaque, clear, half

        GrayImage image = PngDecoder.Decode(PngWriter.Write(3, 1, 8, 6, rows, filters: [4]));

        Assert.Equal([0, 255, 127], image.Pixels);
    }

    [Fact]
    public void Gray_with_alpha_is_laid_over_white()
    {
        byte[][] rows = [[0, 255, 0, 0, 100, 255]];

        Assert.Equal([0, 255, 100], PngDecoder.Decode(PngWriter.Write(3, 1, 8, 4, rows)).Pixels);
    }

    [Theory]
    [InlineData(1, new byte[] { 0b1010_0000 }, new byte[] { 255, 0, 255, 0 })]
    [InlineData(2, new byte[] { 0b0001_1011 }, new byte[] { 0, 85, 170, 255 })]
    [InlineData(4, new byte[] { 0x0F, 0x80 }, new byte[] { 0, 255, 136, 0 })]
    public void Gray_below_8_bits_is_scaled_to_full_range(int bitDepth, byte[] row, byte[] expected)
    {
        Assert.Equal(expected, PngDecoder.Decode(PngWriter.Write(4, 1, bitDepth, 0, [row])).Pixels);
    }

    [Fact]
    public void Sixteen_bit_gray_keeps_its_top_byte()
    {
        byte[][] rows = [[0x12, 0x34, 0xFF, 0xFF, 0x00, 0x00]];

        Assert.Equal([0x12, 0xFF, 0x00], PngDecoder.Decode(PngWriter.Write(3, 1, 16, 0, rows, filters: [2])).Pixels);
    }

    [Fact]
    public void Sixteen_bit_color_with_alpha_is_read()
    {
        byte[][] rows = [[0, 0, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0]];

        Assert.Equal([0, 255], PngDecoder.Decode(PngWriter.Write(2, 1, 16, 6, rows, filters: [1])).Pixels);
    }

    [Fact]
    public void Palette_pictures_use_their_color_table_and_its_transparency()
    {
        byte[] palette = [0, 0, 0, 255, 255, 255, 255, 0, 0];
        byte[][] rows = [[0b0001_1000]];                                // 2-bit indexes 0, 1, 2, 0

        GrayImage image = PngDecoder.Decode(PngWriter.Write(4, 1, 2, 3, rows, palette: palette, transparency: [255, 255, 0]));

        Assert.Equal([0, 255, 255, 0], image.Pixels);                // index 2 is fully see-through
    }

    [Fact]
    public void A_transparent_gray_value_counts_as_white()
    {
        byte[][] rows = [[0, 9, 9]];

        Assert.Equal([0, 255, 255], PngDecoder.Decode(PngWriter.Write(3, 1, 8, 0, rows, transparency: [0, 9])).Pixels);
    }

    [Fact]
    public void Interlaced_pictures_are_refused_with_a_reason()
    {
        byte[] png = PngWriter.Write(1, 1, 8, 0, [[0]], interlaced: true);

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PngDecoder.Decode(png));
        Assert.Contains("interlaced", error.Message);
    }

    [Fact]
    public void Something_that_is_not_a_png_is_refused()
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(
            () => PngDecoder.Decode("GIF89a and then some more bytes here..."u8.ToArray()));

        Assert.Equal("The picture is not a PNG.", error.Message);
    }

    [Fact]
    public void Missing_picture_data_is_refused()
    {
        byte[] png = PngWriter.Solid(4, 4, 0);
        byte[] cut = png[..(png.Length - 30)];

        Assert.Throws<InvalidDataException>(() => PngDecoder.Decode(cut));
    }
}
