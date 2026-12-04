using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Machine;

/// <summary>
/// Checks against the one real job we have from the old driver. These are the tests
/// that tie our code to what the laser has actually accepted.
/// </summary>
public class CapturedJobTests
{
    private const int XOffset = 490;

    private static readonly DecodedJob Capture = JobDecoder.Decode(TestFiles.Read(TestFiles.CapturedJob));

    [Fact]
    public void The_decoder_reads_the_whole_real_job()
    {
        Assert.Equal("Untitled-1", Capture.Name);
        Assert.Equal(1000, Capture.Rows.Count);
        Assert.Equal(8, Capture.Cuts.Count);
        Assert.Equal(new PixelPoint(4741, 1), Capture.End);
    }

    [Fact]
    public void The_real_job_sets_all_16_pens_to_the_driver_defaults()
    {
        Assert.Equal(16, Capture.Pens.Count);
        Assert.All(Capture.Pens, pen => Assert.Equal(new PenSetting(500, 50), pen));
    }

    [Fact]
    public void The_real_job_cut_the_red_square_with_the_gray_pen()
    {
        // This is the "multiple power levels don't work" bug: red arrived as gray, pen 14.
        Assert.Equal(new List<int> { 1, 14 }, Capture.PenSelections);
        Assert.Equal(
            new List<PixelPoint> { new(740, 249), new(1240, 249), new(1240, 749), new(740, 749), new(740, 249) },
            Capture.CutPoints(14));
    }

    [Fact]
    public void The_real_job_engraves_one_area_with_pen_1()
    {
        Assert.Equal((740, 1249, 2407, 2748), Capture.EngravedBounds(1));
        Assert.Empty(Capture.RowsFor(14));
    }

    [Fact]
    public void The_real_job_starts_each_row_from_the_end_nearer_the_head()
    {
        // Mostly that means alternating. Once, where a narrow band is followed by a wide
        // one, the driver goes back to the left and runs left to right twice in a row.
        int sameDirectionTwice = 0;
        for (int i = 1; i < Capture.Rows.Count; i++)
        {
            DecodedRow previous = Capture.Rows[i - 1], row = Capture.Rows[i];
            int head = previous.LeftToRight ? previous.Right : previous.Left;
            bool leftIsNearer = Math.Abs(head - row.Left) <= Math.Abs(head - row.Right);

            Assert.Equal(leftIsNearer, row.LeftToRight);
            if (row.LeftToRight == previous.LeftToRight) sameDirectionTwice++;
        }
        Assert.Equal(1, sameDirectionTwice);
    }

    [Fact]
    public void The_real_job_uses_a_different_row_width_for_each_band_of_the_drawing()
    {
        List<int> widths = Capture.Rows.Select(r => r.Pixels.Length * 8).Distinct().Order().ToList();

        Assert.Equal(new List<int> { 576, 832, 1600, 1792, 1856 }, widths);
    }

    [Fact]
    public void RasterPadBytes_matches_the_blank_run_up_in_the_real_job()
    {
        DecodedRow first = Capture.Rows[0];
        int blankPixels = first.BurnedXs().First() - first.Left;

        Assert.Equal(MercuryMachine.RasterPadBytes(speedTenths: 500, dpi: 500) * 8, blankPixels);
    }

    [Fact]
    public void RasterRowEncoder_reproduces_every_row_of_the_real_job()
    {
        foreach (DecodedRow row in Capture.Rows)
        {
            byte[] asTravelled = row.LeftToRight ? row.Pixels : RasterRowEncoder.Mirror(row.Pixels);

            Assert.Equal(row.Sent, RasterRowEncoder.Encode(asTravelled));
        }
    }

    [Fact]
    public void JobWriter_reproduces_the_real_job_from_its_first_row_to_its_last_cut()
    {
        // Rebuild the same drawing from what the decoder saw, with the same pen settings.
        (int left, int top, int right, int bottom) = Capture.EngravedBounds(1);
        MonoBitmap bitmap = new(right - left + 1, bottom - top + 1);
        foreach (PixelPoint pixel in Capture.BurnedPixels(1)) bitmap.Set(pixel.X - left, pixel.Y - top);

        JobWriter writer = new(500, Capture.Name, Capture.Pens);
        writer.EngraveBitmap(1, left - XOffset, top, bitmap);
        foreach (int pen in new[] { 1, 14 })
        {
            List<PixelPoint> onPage = Capture.CutPoints(pen).Select(p => new PixelPoint(p.X - XOffset, p.Y)).ToList();
            writer.CutPath(pen, onPage);
        }
        byte[] ours = writer.Finish(parkAtPageX: null);

        // Everything matches except the very end, where the driver parks at the edge of
        // its page (PR4001,-248) and we were told not to park.
        byte[] real = TestFiles.Read(TestFiles.CapturedJob);
        int realBodyLength = LastIndexOf(real, "PU;PR4001,-248;PG;");
        int ourBodyLength = LastIndexOf(ours, "PU;PG;");

        Assert.Equal(real[..realBodyLength], ours[..ourBodyLength]);
    }

    private static int LastIndexOf(byte[] data, string tail)
    {
        string text = System.Text.Encoding.Latin1.GetString(data);
        Assert.EndsWith(tail, text);
        return text.Length - tail.Length;
    }
}
