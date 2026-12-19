using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Imaging;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Machine;

/// <summary>
/// Checks 3D mode against jobs printed to a file by the old driver on 2026-12-18, from
/// CorelDRAW, of a picture whose grays we know (gray-ramp-3d.png, made by tools/make_gray_ramp.py).
/// </summary>
public class CapturedDepthJobTests
{
    private const int XOffset = 490;

    // Where the picture's first pixel landed in the captures, in machine pixels.
    private const int PictureLeft = 5968, PictureTop = 4357;

    private static readonly GrayImage Ramp = PngDecoder.Decode(TestFiles.Read("gray-ramp-3d.png"));

    [Theory]
    [InlineData("ramp-3d-p50.bin", 50)]
    [InlineData("ramp-3d-p100.bin", 100)]
    public void Our_writer_makes_the_same_job_from_the_same_picture(string file, int power)
    {
        byte[] real = TestFiles.Read(file);
        DecodedJob capture = JobDecoder.Decode(real);
        Assert.Equal(new PenSetting(500, power), capture.Pens[0]);

        GrayBitmap levels = new(Ramp.Width, Ramp.Height);
        ImageRasterizer.DrawDepth(levels, 0, 0, Ramp, Affine.Identity, whiteLevel: 0, penPower: power);
        JobWriter writer = new(500, capture.Name, capture.Pens);
        writer.EngraveGray(1, PictureLeft - XOffset, PictureTop, levels);

        // Everything but the final park, which depends on the page in CorelDRAW.
        Assert.Equal(UpToRasterEnd(real), UpToRasterEnd(writer.Finish(parkAtPageX: null)));
    }

    [Fact]
    public void Stamp_mode_sends_the_same_kind_of_job_with_sloped_edges()
    {
        DecodedJob stamp = JobDecoder.Decode(TestFiles.Read("ramp-stamp-p50.bin"));

        Assert.Contains("ESC%D", stamp.Commands);
        Assert.Equal([0, 19, 39, 59, 79, 100], stamp.Rows.SelectMany(r => r.Pixels).Distinct().Order().ToArray());
    }

    private static byte[] UpToRasterEnd(byte[] job)
    {
        int end = Encoding.Latin1.GetString(job).IndexOf("\x1b%E;", StringComparison.Ordinal);
        Assert.True(end > 0);
        return job[..(end + 4)];
    }
}
