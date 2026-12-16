using MercuryLaser.Configuration;
using MercuryLaser.LightBurn;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

/// <summary>
/// Chris's drawing with a second page, and then a third, saved from LightBurn 2.2.02. Before
/// these files the page check was built on a guess, and the two-page file went straight
/// through it with both pages stacked.
/// </summary>
public class RealTwoPageFileTests
{
    private static readonly string FilePath = TestFiles.PathTo(TestFiles.TwoPageLightBurnProject);

    [Fact]
    public void Both_pages_are_found_by_name()
    {
        Assert.Equal("Page 1 | Page 2", string.Join(" | ", LbrnReader.Read(FilePath).PageNames));
    }

    [Fact]
    public void It_is_refused_instead_of_sending_both_pages_stacked()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Read(FilePath)));

        Assert.StartsWith("This LightBurn file has 2 pages (Page 1, Page 2).", error.Message);
    }

    [Fact]
    public void A_third_page_is_one_more_group_after_the_second()
    {
        string threePages = TestFiles.PathTo(TestFiles.ThreePageLightBurnProject);

        Assert.Equal("Page 1 | Page 2 | Hi Claude, here is a 3rd page",
                     string.Join(" | ", LbrnReader.Read(threePages).PageNames));
        Assert.Throws<InvalidOperationException>(
            () => LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Read(threePages)));
    }

    [Fact]
    public void A_device_with_its_origin_at_back_left_saves_MirrorY_only()
    {
        LbrnProject project = LbrnReader.Read(FilePath);

        Assert.Equal("Murcury", project.DeviceName);
        Assert.False(project.MirrorX);
        Assert.True(project.MirrorY);
        Assert.Equal(LightBurnOrigin.TopLeft, LightBurnConverter.OriginOf(project));
    }
}
