using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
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
    public void Each_page_is_sent_on_its_own_and_the_saved_page_is_the_default()
    {
        LaserJob first = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Read(FilePath, page: 0));
        LaserJob second = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Read(FilePath, page: 1));
        LaserJob unchosen = LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Read(FilePath));

        Assert.Equal(second.Bytes, unchosen.Bytes);                     // saved with page 2 showing
        Assert.NotEqual(first.Bytes, second.Bytes);
        Assert.Equal(1, unchosen.Pages!.Saved);
        Assert.NotNull(second.Thumbnail);
        Assert.Null(first.Thumbnail);                                   // LightBurn's picture is of page 2
    }

    [Fact]
    public void The_second_page_is_made_of_copies_that_use_the_first_pages_points()
    {
        // Page 2's paths spell out no points of their own: all come from page 1 by VertID.
        LbrnProject second = LbrnReader.Read(FilePath, page: 1);

        Assert.Empty(second.Notes);                                     // a path whose points were not found would be noted
        Assert.True(second.Layers.Sum(l => l.Paths.Count) >= 7);        // six paths and a rectangle
    }

    [Fact]
    public void A_third_page_is_one_more_group_after_the_second()
    {
        string threePages = TestFiles.PathTo(TestFiles.ThreePageLightBurnProject);

        Assert.Equal("Page 1 | Page 2 | Hi Claude, here is a 3rd page",
                     string.Join(" | ", LbrnReader.Read(threePages).PageNames));
        LbrnProject face = LbrnReader.Read(threePages);                 // saved with the third page showing
        Assert.Equal(2, face.Page);
        Assert.Equal(4, face.Layers.Sum(l => l.Paths.Count));           // the four ovals, and nothing from pages 1 and 2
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
