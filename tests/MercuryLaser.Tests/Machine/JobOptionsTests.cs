using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Machine;

public class JobOptionsTests
{
    private static readonly PenSetting[] OnePen = [new(500, 50)];

    [Fact]
    public void Default_options_write_RS65535()
    {
        DecodedJob job = JobDecoder.Decode(new JobWriter(500, "Job", OnePen).Finish(null));

        Assert.Equal(65535, job.AirMask);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Air_mask_is_written_as_given(int mask)
    {
        JobOptions options = new() { AirMask = mask };
        DecodedJob job = JobDecoder.Decode(new JobWriter(500, "Job", OnePen, options).Finish(null));

        Assert.Equal(mask, job.AirMask);
    }

    // ---- row forms ----

    [Fact]
    public void Defaults_write_the_same_bytes_as_before()
    {
        JobOptions spelledOut = new() { OneDirection = false, RowStep = 1, BottomUp = false, RunUpScale = 1.0 };

        byte[] withNull = Engrave(Triangle(), null);

        Assert.Equal(withNull, Engrave(Triangle(), JobOptions.Default));
        Assert.Equal(withNull, Engrave(Triangle(), spelledOut));
    }

    [Fact]
    public void One_direction_rows_all_run_left_to_right()
    {
        DecodedJob plain = JobDecoder.Decode(Engrave(Triangle(), null));
        DecodedJob job = JobDecoder.Decode(Engrave(Triangle(), new JobOptions { OneDirection = true }));

        Assert.Equal(Triangle().Height, job.Rows.Count);
        Assert.All(job.Rows, row => Assert.True(row.LeftToRight));
        Assert.Contains(plain.Rows, row => !row.LeftToRight);           // the default really goes both ways
        Assert.True(plain.BurnedPixels(1).SetEquals(job.BurnedPixels(1)));
    }

    [Fact]
    public void One_direction_returns_with_one_combined_move_and_not_after_the_last_row()
    {
        JobWriter writer = new(500, "Job", OnePen, new JobOptions { OneDirection = true });
        writer.EngraveBitmap(1, 100, 50, MonoBitmap.Solid(20, 6));
        byte[] bytes = writer.Finish(null);
        DecodedJob job = JobDecoder.Decode(bytes);

        int width = job.Rows[0].Pixels.Length * 8;
        Assert.Equal(5, job.Commands.Count(c => c == $"PR-{width},1"));
        Assert.DoesNotContain(job.Commands, c => c == "PR0,1");
        Assert.Contains($"PR{width},0;\x1b%E;", Encoding.Latin1.GetString(bytes));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Row_step_skips_rows(int step)
    {
        JobWriter writer = new(500, "Job", OnePen, new JobOptions { RowStep = step });
        writer.EngraveBitmap(1, 100, 50, MonoBitmap.Solid(20, 16));
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(16 / step, job.Rows.Count);
        Assert.Equal(50, job.Rows[0].Y);
        for (int i = 1; i < job.Rows.Count; i++) Assert.Equal(step, job.Rows[i].Y - job.Rows[i - 1].Y);
        Assert.Equal(20 * 16 / step, job.BurnedPixels(1).Count);
    }

    [Fact]
    public void Bottom_up_sends_the_last_row_first_and_the_picture_is_the_same()
    {
        DecodedJob topDown = JobDecoder.Decode(Engrave(Triangle(), null));
        DecodedJob bottomUp = JobDecoder.Decode(Engrave(Triangle(), new JobOptions { BottomUp = true }));

        Assert.Equal(topDown.Rows[^1].Y, bottomUp.Rows[0].Y);
        for (int i = 1; i < bottomUp.Rows.Count; i++) Assert.Equal(-1, bottomUp.Rows[i].Y - bottomUp.Rows[i - 1].Y);
        Assert.True(topDown.BurnedPixels(1).SetEquals(bottomUp.BurnedPixels(1)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Bottom_up_with_a_row_step_sends_the_same_rows_in_reverse(int step)
    {
        MonoBitmap picture = MonoBitmap.Solid(20, 11);
        DecodedJob topDown = JobDecoder.Decode(Engrave(picture, new JobOptions { RowStep = step }));
        DecodedJob bottomUp = JobDecoder.Decode(Engrave(picture, new JobOptions { RowStep = step, BottomUp = true }));

        int[] topDownYs = topDown.Rows.Select(r => r.Y).ToArray();
        int[] bottomUpYs = bottomUp.Rows.Select(r => r.Y).ToArray();
        Assert.Equal(topDownYs.Reverse(), bottomUpYs);
        Assert.True(topDown.BurnedPixels(1).SetEquals(bottomUp.BurnedPixels(1)));
    }

    [Theory]
    [InlineData(1.0, 18)]                // speed 50.0 at 500 DPI: the capture's 18 bytes
    [InlineData(0.5, 9)]
    [InlineData(0.25, 4)]                // 4.5 rounds to even
    public void Run_up_scale_shrinks_the_padding(double scale, int padBytes)
    {
        JobWriter writer = new(500, "Job", OnePen, new JobOptions { RunUpScale = scale });
        writer.FillRect(1, 100, 50, 64, 1);                             // exactly 8 bytes of content
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        DecodedRow row = Assert.Single(job.Rows);
        int leading = Array.FindIndex(row.Pixels, b => b != 0);
        int trailing = row.Pixels.Length - 1 - Array.FindLastIndex(row.Pixels, b => b != 0);
        Assert.Equal(padBytes, leading);
        Assert.InRange(trailing, padBytes, padBytes + 7);                // the row is rounded up to 8 bytes
        Assert.Equal(100 + 490, job.BurnedPixels(1).Min(p => p.X));     // the work does not move
    }

    [Fact]
    public void Row_step_3_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new JobWriter(500, "Job", OnePen, new JobOptions { RowStep = 3 }));
    }

    [Theory]
    [InlineData(0.2)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void Run_up_scale_outside_a_quarter_to_one_is_refused(double scale)
    {
        Assert.Throws<ArgumentException>(() => new JobWriter(500, "Job", OnePen, new JobOptions { RunUpScale = scale }));
    }

    [Fact]
    public void Decoder_reads_a_combined_return_and_an_upward_step_as_travel()
    {
        // Written by hand from docs/job-format.md, not by JobWriter: one 64 px row
        // left to right, back and down in one move, then a row one line up.
        const string Row = "\x1b*b6W\x00\x08\x08\xff\x00\x00";
        string text = "\x1b%NJob\x1bIN;" + string.Concat(Enumerable.Repeat("VS500;FS50;", 16)) +
                      "RS65535;PIAuto;IP0,0,2032,2032;SC0,500,0,500;PA999,50;SP1;PR1,0;\x1b%A;" +
                      Row + "PR64,0;PR-64,1;" + Row + "PR64,0;PR-64,-1;" + Row + "PR64,0;\x1b%E;PU;PG;";
        DecodedJob job = JobDecoder.Decode(Encoding.Latin1.GetBytes(text));

        Assert.Equal([50, 51, 50], job.Rows.Select(r => r.Y));
        Assert.All(job.Rows, row => Assert.Equal(1000, row.Left));
        Assert.All(job.Rows, row => Assert.True(row.LeftToRight));
    }

    private static byte[] Engrave(MonoBitmap picture, JobOptions? options)
    {
        JobWriter writer = new(500, "Job", OnePen, options);
        writer.EngraveBitmap(1, 100, 50, picture);
        return writer.Finish(null);
    }

    /// <summary>A right triangle, 40 rows: row r is 5r + 1 pixels wide, so row order and widths show.</summary>
    private static MonoBitmap Triangle()
    {
        MonoBitmap picture = new(200, 40);
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x <= y * 5; x++) picture.Set(x, y);
        }
        return picture;
    }
}
