using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Conversion;

public class TableFitTests
{
    [Fact]
    public void A_wide_view_is_limited_by_its_height_and_the_table_is_centered()
    {
        // The Mercury's table in a view twice as wide as it needs to be.
        TableFit fit = TableFit.Inside(viewWidth: 1270 + 20, viewHeight: 458 + 20, tableWidthMm: 635, tableHeightMm: 458, margin: 10);

        Assert.Equal(1.0, fit.Scale, 6);
        Assert.Equal((1290 - 635) / 2.0, fit.Left, 6);
        Assert.Equal(10.0, fit.Top, 6);
    }

    [Fact]
    public void A_tall_view_is_limited_by_its_width()
    {
        TableFit fit = TableFit.Inside(viewWidth: 337.5, viewHeight: 2000, tableWidthMm: 635, tableHeightMm: 458, margin: 10);

        Assert.Equal(0.5, fit.Scale, 6);
        Assert.Equal(10.0, fit.Left, 6);
        Assert.Equal((2000 - 229) / 2.0, fit.Top, 6);
    }

    [Fact]
    public void The_home_corner_is_the_top_left_of_the_table_and_the_far_corner_the_bottom_right()
    {
        TableFit fit = TableFit.Inside(655, 478, 635, 458, margin: 10);

        Assert.Equal(new Point2(10, 10), fit.ToView(new Point2(0, 0)));
        Point2 far = fit.ToView(new Point2(635, 458));
        Assert.Equal(645.0, far.X, 6);
        Assert.Equal(468.0, far.Y, 6);
    }

    [Fact]
    public void Points_keep_their_proportions()
    {
        TableFit fit = TableFit.Inside(1280, 926, 635, 458, margin: 5);     // 2 pixels per mm

        Point2 point = fit.ToView(new Point2(100, 50));

        Assert.Equal(5 + 200.0, point.X, 6);
        Assert.Equal(5 + 100.0, point.Y, 6);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(15, 400)]
    public void A_view_too_small_for_its_margins_still_gives_a_usable_fit(double width, double height)
    {
        TableFit fit = TableFit.Inside(width, height, 635, 458, margin: 10);

        Assert.True(fit.Scale > 0);
        Assert.False(double.IsNaN(fit.Left) || double.IsInfinity(fit.Left));
    }
}
