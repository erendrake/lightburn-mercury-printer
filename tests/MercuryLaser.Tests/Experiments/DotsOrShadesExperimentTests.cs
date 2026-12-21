using MercuryLaser.Configuration;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Imaging;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>Experiment 28 (one picture as shades and as dots), read back with JobDecoder.</summary>
public class DotsOrShadesExperimentTests
{
    private static DecodedJob Decode(int step)
    {
        Experiment experiment = DotsOrShadesExperiment.Create();
        return JobDecoder.Decode(experiment.Steps[step].BuildJob(
            new ExperimentContext(new LaserSettings(), ExperimentValues.Defaults(experiment))).Bytes);
    }

    [Fact]
    public void The_same_picture_goes_out_as_levels_and_then_as_dots_behind_it()
    {
        DecodedJob shades = Decode(0), dots = Decode(1);
        Assert.All(shades.Rows, row => Assert.True(row.Gray));
        Assert.All(dots.Rows, row => Assert.False(row.Gray));
        Assert.Equal(new PenSetting(500, 40), shades.Pens[0]);
        Assert.Equal(shades.Pens[0], dots.Pens[0]);

        // The strip alone runs through nearly every level the power allows.
        int levels = shades.Rows.SelectMany(row => row.Pixels).Distinct().Count();
        Assert.InRange(levels, 70, 80);

        (int left, int top, int right, int bottom) = shades.EngravedBounds(1);
        (int dotsLeft, int dotsTop, int dotsRight, int dotsBottom) = dots.EngravedBounds(1);
        Assert.InRange(right - left, 1100, 1182);                       // 60 mm at 500 DPI, less the white end of the strip
        Assert.InRange(dotsRight - right, -5, 5);
        Assert.InRange(top - dotsTop, 880, 890);                        // 45 mm further back
        Assert.True(dotsBottom < top, "The dots must be behind the shades.");
        Assert.True(dotsLeft > 0);
        Assert.True(bottom > top);
    }

    [Fact]
    public void The_picture_has_white_black_and_a_smooth_strip()
    {
        GrayImage picture = TestPicture.Create();
        int front = picture.Height - 1;
        Assert.Equal(255, picture[0, front]);
        Assert.Equal(0, picture[picture.Width - 1, front]);
        for (int x = 1; x < picture.Width; x++) Assert.InRange(picture[x - 1, front] - picture[x, front], 0, 1);
        Assert.Equal(255, picture[0, 0]);
    }
}
