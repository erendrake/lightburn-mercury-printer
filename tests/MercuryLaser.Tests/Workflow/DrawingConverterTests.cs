using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Tests.Support;
using MercuryLaser.Workflow;

namespace MercuryLaser.Tests.Workflow;

public class DrawingConverterTests
{
    [Fact]
    public void A_LightBurn_file_goes_through_the_LightBurn_reader()
    {
        LaserJob job = DrawingConverter.ConvertFile(new LaserSettings(), TestFiles.PathTo(TestFiles.LightBurnProject));

        Assert.Contains("Read as: LightBurn 2.2.02 file", job.Report);
    }

    [Fact]
    public void An_xps_printout_goes_through_the_XPS_reader()
    {
        string path = XpsFile.SaveTemp(XpsFile.Page("<Path Data=\"M 96,96 L 192,96 192,192 Z\" Stroke=\"#FFFF0000\"/>"));
        try
        {
            LaserJob job = DrawingConverter.ConvertFile(new LaserSettings(), path);

            Assert.Contains("#FF0000", job.Report);
            Assert.Equal(3, JobDecoder.Decode(job.Bytes).Cuts.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("drawing.svg")]
    [InlineData("drawing.pdf")]
    [InlineData("drawing")]
    public void Other_kinds_of_file_are_refused_with_advice(string name)
    {
        NotSupportedException error = Assert.Throws<NotSupportedException>(
            () => DrawingConverter.ConvertFile(new LaserSettings(), name));

        Assert.Contains("Use a LightBurn .lbrn2 file or an XPS printout", error.Message);
    }

    [Fact]
    public void The_extension_is_matched_whatever_its_letter_case()
    {
        string upper = Path.Combine(Path.GetTempPath(), $"test-{Guid.NewGuid():N}.LBRN2");
        File.Copy(TestFiles.PathTo(TestFiles.LightBurnProject), upper);
        try
        {
            Assert.NotEmpty(DrawingConverter.ConvertFile(new LaserSettings(), upper).Bytes);
        }
        finally
        {
            File.Delete(upper);
        }
    }
}
