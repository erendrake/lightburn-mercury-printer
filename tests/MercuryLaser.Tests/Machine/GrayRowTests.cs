using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Machine;

/// <summary>
/// 3D (stamp) mode rows: one byte per pixel after <c>ESC %D;</c>. The form is
/// the old driver's (CapturedDepthJobTests checks it against real jobs); not run on the laser.
/// The checks decode the job with <see cref="JobDecoder"/>, which reads the form on its own.
/// </summary>
public class GrayRowTests
{
    private static readonly PenSetting[] OnePen = [new(500, 50)];

    /// <summary>A small picture with a different level in most pixels, blank first and last columns, and a blank row.</summary>
    private static GrayBitmap Ramp()
    {
        GrayBitmap bitmap = new(40, 6);
        for (int y = 0; y < bitmap.Height; y++)
        {
            if (y == 3) continue;                                       // a blank row in the middle
            for (int x = 2; x < bitmap.Width - 3; x++) bitmap[x, y] = (byte)(x * 5 + y);
        }
        return bitmap;
    }

    [Fact]
    public void Gray_rows_start_with_ESC_percent_D()
    {
        JobWriter writer = new(500, "Gray", OnePen);
        writer.EngraveGray(1, 100, 200, Ramp());
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Contains("ESC*b1M;ESC%D;", job.CommandText);
        Assert.DoesNotContain("ESC%A", job.Commands);
        Assert.EndsWith("ESC%E;PU;PG;", job.CommandText);
        Assert.All(job.Rows, row => Assert.True(row.Gray));
    }

    [Fact]
    public void Gray_rows_decode_to_the_same_levels()
    {
        GrayBitmap bitmap = Ramp();
        const int left = 100, top = 200;
        JobWriter writer = new(500, "Gray", OnePen);
        writer.EngraveGray(1, left, top, bitmap);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        int xOffset = MercuryMachine.XOffset(500);
        Dictionary<PixelPoint, byte> sent = [];
        foreach (DecodedRow row in job.Rows)
        {
            for (int i = 0; i < row.Pixels.Length; i++)
            {
                if (row.Pixels[i] != 0) sent[new PixelPoint(row.Left + i - xOffset - left, row.Y - top)] = row.Pixels[i];
            }
        }

        Dictionary<PixelPoint, byte> expected = [];
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap[x, y] != 0) expected[new PixelPoint(x, y)] = bitmap[x, y];
            }
        }
        Assert.Equal(expected.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X), sent.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X));

        // Five rows sent (the blank one is skipped), back and forth.
        Assert.Equal(5, job.Rows.Count);
        Assert.Contains(job.Rows, row => !row.LeftToRight);

        // Padding is counted in pixels, and the row is rounded up to a multiple of 8.
        int pad = MercuryMachine.RasterPadPixels(500, 500);
        DecodedRow first = job.Rows[0];
        Assert.Equal((pad + 35 + pad + 7) / 8 * 8, first.Pixels.Length);
        Assert.Equal(left + 2 + xOffset - pad, first.Left);
        Assert.All(first.Pixels[..pad], b => Assert.Equal(0, b));
        Assert.Equal(new byte[] { 10, 15 }, first.Pixels[pad..(pad + 2)]);
    }

    [Fact]
    public void Gray_rows_travel_the_pixel_count_and_say_it_in_the_length()
    {
        GrayBitmap bitmap = new(3, 1);
        bitmap[0, 0] = 7;
        bitmap[1, 0] = 7;
        bitmap[2, 0] = 9;
        JobWriter writer = new(500, "Gray", OnePen);
        writer.EngraveGray(1, 100, 200, bitmap);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        int pad = MercuryMachine.RasterPadPixels(500, 500);
        int length = (pad + 3 + pad + 7) / 8 * 8;
        DecodedRow row = Assert.Single(job.Rows);
        // ESC*b<n>W, two-byte length (the pixel count), runs of (count, value) split at 128, 00 00.
        byte[] payload = [(byte)(length >> 8), (byte)length, 128, 0, (byte)(pad - 128), 0, 2, 7, 1, 9, 128, 0, (byte)(length - pad - 3 - 128), 0, 0, 0];
        Assert.Equal([.. "\x1b*b16W"u8, .. payload], row.Sent);
        // The decoder has already checked that the move after the row is the pixel count.
        Assert.Equal(length, row.Right - row.Left);
    }

    [Fact]
    public void A_right_to_left_gray_row_is_the_same_bytes_in_reverse_order()
    {
        GrayBitmap bitmap = new(3, 2);
        bitmap[0, 0] = 1;
        bitmap[0, 1] = 1;
        bitmap[1, 1] = 2;
        bitmap[2, 1] = 0x80;                                            // a bit order flip would turn this into 1
        JobWriter writer = new(500, "Gray", OnePen);
        writer.EngraveGray(1, 100, 200, bitmap);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        DecodedRow second = job.Rows[1];
        Assert.False(second.LeftToRight);
        int pad = MercuryMachine.RasterPadPixels(500, 500);
        Assert.Equal(new byte[] { 1, 2, 0x80 }, second.Pixels[pad..(pad + 3)]);
    }

    [Fact]
    public void Mixing_gray_and_black_and_white_is_refused()
    {
        JobWriter grayFirst = new(500, "Mix", OnePen);
        grayFirst.EngraveGray(1, 100, 200, Ramp());
        Assert.Throws<InvalidOperationException>(() => grayFirst.FillRect(1, 100, 400, 50, 50));

        JobWriter blackFirst = new(500, "Mix", OnePen);
        blackFirst.FillRect(1, 100, 400, 50, 50);
        Assert.Throws<InvalidOperationException>(() => blackFirst.EngraveGray(1, 100, 200, Ramp()));
    }

    [Fact]
    public void Gray_rows_and_line_work_in_one_job()
    {
        JobWriter writer = new(500, "Gray", [new(500, 50), new(500, 20)]);
        writer.EngraveGray(1, 100, 200, Ramp());
        writer.CutPath(2, [new PixelPoint(100, 300), new PixelPoint(200, 300)]);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(5, job.Rows.Count);
        Assert.Single(job.Cuts);
        Assert.Contains("ESC%E;SP2;PR;PU", job.CommandText);

        JobWriter late = new(500, "Gray", OnePen);
        late.CutPath(1, [new PixelPoint(100, 300), new PixelPoint(200, 300)]);
        Assert.Throws<InvalidOperationException>(() => late.EngraveGray(1, 100, 200, Ramp()));
    }

    [Fact]
    public void A_blank_first_picture_still_fixes_the_job_as_gray()
    {
        JobWriter writer = new(500, "Mix", OnePen);
        writer.EngraveGray(1, 100, 200, new GrayBitmap(10, 10));       // all level 0: nothing sent
        Assert.Throws<InvalidOperationException>(() => writer.FillRect(1, 100, 400, 50, 50));
    }

    [Fact]
    public void A_gray_row_longer_than_the_two_byte_length_is_refused()
    {
        int pad = MercuryMachine.RasterPadPixels(500, 500);
        GrayBitmap fits = Solid(65528 - 2 * pad);
        JobWriter ok = new(500, "Wide", OnePen);
        ok.EngraveGray(1, 100, 200, fits);
        Assert.Equal(65528, Assert.Single(JobDecoder.Decode(ok.Finish(null)).Rows).Pixels.Length);

        JobWriter tooWide = new(500, "Wide", OnePen);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => tooWide.EngraveGray(1, 100, 200, Solid(65528 - 2 * pad + 1)));
        Assert.Equal("An engraved area is too wide for one row of the laser's job format. Make it narrower.", error.Message);
    }

    [Fact]
    public void A_black_and_white_row_longer_than_the_two_byte_length_is_refused()
    {
        // 65,536 bytes of content is 524,288 pixels: far wider than the table, but the writer must still refuse it plainly.
        JobWriter writer = new(500, "Wide", OnePen);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => writer.FillRect(1, 100, 200, 65536 * 8, 1));
        Assert.Contains("too wide for one row", error.Message);
    }

    private static GrayBitmap Solid(int width)
    {
        GrayBitmap bitmap = new(width, 1);
        for (int x = 0; x < width; x++) bitmap[x, 0] = 50;
        return bitmap;
    }

    [Fact]
    public void Gray_level_at_FS50_tops_out_at_100()
    {
        Assert.Equal(0, MercuryMachine.GrayLevel(0, 50));
        Assert.Equal(100, MercuryMachine.GrayLevel(15, 50));
        Assert.Equal(53, MercuryMachine.GrayLevel(8, 50));              // shoulder 53 x top 100 / 100
        Assert.Equal(105, MercuryMachine.GrayLevel(8, 100));            // 53 x 199 / 100, rounded down
        Assert.Equal(199, MercuryMachine.GrayLevel(15, 100));
        Assert.Equal(0, MercuryMachine.GrayLevel(15, 0));
        Assert.Equal(16, MercuryMachine.ShoulderTable.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => MercuryMachine.GrayLevel(16, 50));
        Assert.Throws<ArgumentOutOfRangeException>(() => MercuryMachine.GrayLevel(3, 101));
        Assert.Equal(10, MercuryMachine.GrayTop(5));
        Assert.Throws<ArgumentOutOfRangeException>(() => MercuryMachine.GrayTop(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MercuryMachine.GrayTop(101));
    }

    // ---- the limit check reads gray jobs ----

    /// <summary>
    /// One gray row whose run-length bytes spell "SP9;" twice, so a scanner that did not skip
    /// the row's payload by its length would think pen 9 (power 100) was selected.
    /// </summary>
    private static LaserJob TrapJob(int pen1Power)
    {
        PenSetting[] pens = [new(500, pen1Power), .. Enumerable.Repeat(new PenSetting(500, 0), 7), new(500, 100)];
        GrayBitmap bitmap = new(2 * ('S' + '9'), 1);
        int x = 0;
        for (int repeat = 0; repeat < 2; repeat++)
        {
            for (int n = 0; n < 'S'; n++) bitmap[x++, 0] = (byte)'P';    // count 'S', value 'P'
            for (int n = 0; n < '9'; n++) bitmap[x++, 0] = (byte)';';    // count '9', value ';'
        }
        JobWriter writer = new(500, "Limits", pens);
        writer.EngraveGray(1, 100, 200, bitmap);
        byte[] bytes = writer.Finish(null);
        Assert.Contains("SP9;SP9;", System.Text.Encoding.Latin1.GetString(bytes));
        return new LaserJob(bytes, "");
    }

    [Fact]
    public void The_limit_check_skips_gray_row_payloads()
    {
        Assert.Empty(JobLimitCheck.Warnings(TrapJob(50), new ExperimentLimits(MaxPower: 60)));

        IReadOnlyList<string> warnings = JobLimitCheck.Warnings(TrapJob(80), new ExperimentLimits(MaxPower: 60));
        Assert.Equal(["This step runs at power 80, above the limit of 60 in experiments.json."], warnings);
    }
}
