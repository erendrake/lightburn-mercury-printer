using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;

namespace MercuryLaser.Tests.LightBurn;

public class LightBurnPaletteTests
{
    [Theory]
    [InlineData(0, "#000000")]      // black
    [InlineData(2, "#FF0000")]      // red
    [InlineData(3, "#00E000")]      // LightBurn's green is not pure green
    public void The_layers_checked_against_LightBurns_own_output_have_those_colors(int layer, string expected)
    {
        Assert.Equal(Rgb.Parse(expected), LightBurnPalette.ColorFor(layer));
    }

    [Fact]
    public void There_are_30_numbered_layers_and_2_tool_layers()
    {
        Assert.Equal(32, LightBurnPalette.Count);
        Assert.NotNull(LightBurnPalette.ColorFor(29));
        Assert.NotNull(LightBurnPalette.ColorFor(31));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(32)]
    [InlineData(999)]
    public void A_layer_number_LightBurn_does_not_have_has_no_color(int layer)
    {
        Assert.Null(LightBurnPalette.ColorFor(layer));
    }

    [Fact]
    public void Every_layer_has_its_own_color()
    {
        List<Rgb?> colors = Enumerable.Range(0, LightBurnPalette.Count).Select(LightBurnPalette.ColorFor).ToList();

        Assert.Equal(colors.Count, colors.Distinct().Count());
    }
}
