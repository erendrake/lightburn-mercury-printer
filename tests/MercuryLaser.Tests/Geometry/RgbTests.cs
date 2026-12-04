using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Geometry;

public class RgbTests
{
    [Fact]
    public void Parse_reads_six_digit_colors()
    {
        Assert.Equal(new Rgb(0xFF, 0x80, 0x00), Rgb.Parse("#FF8000"));
    }

    [Fact]
    public void Parse_reads_eight_digit_colors_and_ignores_partial_transparency()
    {
        Assert.Equal(new Rgb(0x11, 0x22, 0x33), Rgb.Parse("#FF112233"));
        Assert.Equal(new Rgb(0x11, 0x22, 0x33), Rgb.Parse("#80112233"));
    }

    [Fact]
    public void Parse_returns_null_for_fully_transparent()
    {
        Assert.Null(Rgb.Parse("#00FFFFFF"));
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#FFF")]
    [InlineData("sc#1,0,0")]
    public void Parse_rejects_anything_that_is_not_a_plain_hex_color(string text)
    {
        Assert.Throws<NotSupportedException>(() => Rgb.Parse(text));
    }

    [Fact]
    public void Parse_allows_spaces_around_the_color()
    {
        Assert.Equal(new Rgb(0, 0, 0), Rgb.Parse("  #000000 "));
    }

    [Fact]
    public void IsWhite_is_true_only_for_pure_white()
    {
        Assert.True(new Rgb(255, 255, 255).IsWhite);
        Assert.False(new Rgb(255, 255, 254).IsWhite);
    }

    [Fact]
    public void DistanceTo_is_zero_for_the_same_color_and_grows_with_difference()
    {
        Rgb red = new(255, 0, 0);

        Assert.Equal(0, red.DistanceTo(red));
        Assert.True(red.DistanceTo(new Rgb(200, 0, 0)) < red.DistanceTo(new Rgb(0, 0, 255)));
    }

    [Fact]
    public void Gray_is_nearer_to_the_gray_pen_than_to_the_red_pen()
    {
        // Why dad's red lines ran on pen 14: red converted to gray is nowhere near red.
        Rgb redAsGray = new(76, 76, 76);

        Assert.True(redAsGray.DistanceTo(new Rgb(128, 128, 128)) < redAsGray.DistanceTo(new Rgb(255, 0, 0)));
    }

    [Fact]
    public void ToString_writes_the_color_the_way_the_settings_file_does()
    {
        Assert.Equal("#00E000", new Rgb(0, 0xE0, 0).ToString());
    }
}
