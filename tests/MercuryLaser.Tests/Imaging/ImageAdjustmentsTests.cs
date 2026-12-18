using MercuryLaser.Imaging;

namespace MercuryLaser.Tests.Imaging;

public class ImageAdjustmentsTests
{
    private static GrayImage Ramp() => new(5, 1, [0, 64, 128, 192, 255]);

    [Fact]
    public void LightBurns_defaults_leave_the_picture_alone()
    {
        GrayImage image = Ramp();

        Assert.False(ImageAdjustments.None.ChangesTones);
        Assert.Same(image, ImageAdjustments.None.Apply(image));
    }

    [Fact]
    public void Brightness_lightens()
    {
        GrayImage result = new ImageAdjustments(1, Brightness: 20, Contrast: 0, EnhanceAmount: 0).Apply(Ramp());

        Assert.Equal([51, 115, 179, 243, 255], result.Pixels);
    }

    [Fact]
    public void Contrast_pushes_away_from_middle_gray()
    {
        GrayImage result = new ImageAdjustments(1, 0, Contrast: 50, EnhanceAmount: 0).Apply(Ramp());

        Assert.Equal(0, result.Pixels[0]);
        Assert.True(result.Pixels[1] < 64);
        Assert.Equal(128, result.Pixels[2]);
        Assert.True(result.Pixels[3] > 192);
    }

    [Fact]
    public void Gamma_above_one_lightens_the_middle_and_keeps_the_ends()
    {
        GrayImage result = new ImageAdjustments(Gamma: 2, 0, 0, 0).Apply(Ramp());

        Assert.Equal(0, result.Pixels[0]);
        Assert.Equal(181, result.Pixels[2]);
        Assert.Equal(255, result.Pixels[4]);
    }

    [Fact]
    public void Enhance_is_reported_but_does_not_count_as_a_tone_change()
    {
        ImageAdjustments enhance = new(1, 0, 0, EnhanceAmount: 50);

        Assert.True(enhance.Enhances);
        Assert.False(enhance.ChangesTones);
    }
}
