using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Tests.Conversion;

public class PenPaletteTests
{
    [Fact]
    public void Sixteen_pens_get_sixteen_different_colors_none_too_pale_for_white()
    {
        List<Rgb> colors = Enumerable.Range(1, 16).Select(PenPalette.For).ToList();

        Assert.Equal(16, colors.Distinct().Count());
        foreach (Rgb color in colors)
        {
            double brightness = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
            Assert.True(brightness < 200, $"{color} is too pale to see on white.");
        }
    }

    [Fact]
    public void Shapes_with_no_color_get_their_pen_color_and_the_rest_keep_theirs()
    {
        Rgb red = new(255, 0, 0);
        JobPicture picture = new(597, 410,
        [
            new PictureShape(1, null, true, false, []),
            new PictureShape(2, red, false, false, []),
            new PictureShape(3, null, false, false, []),
        ])
        { Origin = new OriginMark(new Point2(0, 410), "front left", true, true) };

        JobPicture filled = PenPalette.FillIn(picture)!;

        Assert.Equal([PenPalette.For(1), red, PenPalette.For(3)], filled.Shapes.Select(s => s.Color!.Value));
        Assert.Equal(picture.Origin, filled.Origin);
        Assert.Equal(597, filled.TableWidthMm);
    }

    [Fact]
    public void A_job_with_no_picture_stays_without_one()
    {
        Assert.Null(PenPalette.FillIn(null));
    }
}
