using MercuryLaser.Configuration;

namespace MercuryLaser.Tests.Configuration;

public class BedSizeTests
{
    [Theory]
    [InlineData("24", 24)]
    [InlineData(" 24.5 ", 24.5)]
    [InlineData("24 1/2", 24.5)]
    [InlineData("17 3/4", 17.75)]
    [InlineData("1/2", 0.5)]
    [InlineData("18\"", 18)]
    [InlineData("18 in", 18)]
    [InlineData("12 1/4 inches", 12.25)]
    [InlineData("12 Inch", 12)]
    public void Inches_are_read_the_way_a_tape_measure_says_them(string text, double expected)
    {
        Assert.True(BedSize.TryParseInches(text, out double inches));
        Assert.Equal(expected, inches, 6);
    }

    [Theory]
    [InlineData("")]
    [InlineData("wide")]
    [InlineData("24 5")]
    [InlineData("1/0")]
    [InlineData("-3")]
    [InlineData("24 1/2 3")]
    [InlineData("24,5")]
    public void Anything_else_is_not_read(string text)
    {
        Assert.False(BedSize.TryParseInches(text, out _));
    }

    [Theory]
    [InlineData(25, 18)]
    [InlineData(24, 12)]
    [InlineData(25, 18.03)]                     // 458 mm, the machine's full depth
    public void A_bed_the_laser_can_reach_is_fine(double width, double depth)
    {
        Assert.Null(BedSize.Mistake(width, depth));
    }

    [Theory]
    [InlineData(25.1, 18)]
    [InlineData(25, 18.1)]
    public void A_bed_bigger_than_the_laser_reaches_is_refused(double width, double depth)
    {
        Assert.Equal("The laser can only reach 25 inches wide by 18.03 inches deep. Type a bed that fits in that.",
                     BedSize.Mistake(width, depth));
    }

    [Theory]
    [InlineData(0, 18)]
    [InlineData(25, 0)]
    public void A_bed_with_no_size_is_refused(double width, double depth)
    {
        Assert.Equal("The bed's width and depth must both be more than 0.", BedSize.Mistake(width, depth));
    }

    [Fact]
    public void Read_says_which_box_could_not_be_read()
    {
        Assert.Equal("Type the bed's width in inches, like 24 or 24 1/2.", BedSize.Read("abc", "18", out _, out _));
        Assert.Equal("Type the bed's depth in inches, like 18 or 17 1/2.", BedSize.Read("24", "", out _, out _));
    }

    [Fact]
    public void Read_gives_both_sizes_when_they_are_fine()
    {
        Assert.Null(BedSize.Read("24 1/2", "12", out double width, out double depth));
        Assert.Equal(24.5, width);
        Assert.Equal(12, depth);
    }

    [Fact]
    public void A_bed_is_described_in_inches()
    {
        Assert.Equal("25 x 18.03 in", BedSize.Describe(635, 458));
        Assert.Equal("24 x 12.5 in", BedSize.Describe(609.6, 317.5));
    }
}
