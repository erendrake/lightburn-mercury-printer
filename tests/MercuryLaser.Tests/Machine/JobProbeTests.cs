using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Machine;

/// <summary>
/// The forms only the "only when Chris asks" experiments use: a start measured from the
/// head, a 17th pen, settings changed partway through, and HP-GL shape commands. Every
/// one is a guess or read from the driver; none has run on the laser.
/// </summary>
public class JobProbeTests
{
    private static readonly PenSetting[] TwoPens = [new(100, 10), new(100, 10)];

    private static readonly PixelPoint[] Square = [(100, 100), (600, 100), (600, 600), (100, 600), (100, 100)];

    public static TheoryData<ShapeProbe> AllProbes()
    {
        TheoryData<ShapeProbe> data = [];
        foreach (ShapeProbe probe in Enum.GetValues<ShapeProbe>()) data.Add(probe);
        return data;
    }

    // ---- relative start ----

    [Fact]
    public void Relative_start_begins_with_a_relative_move_and_has_no_park()
    {
        JobWriter writer = new(500, "Job", TwoPens, new JobOptions { RelativeStart = true });
        writer.CutPath(1, Square);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.True(job.StartsRelative);
        Assert.DoesNotContain(job.Commands, c => c.StartsWith("PA"));
        Assert.Contains("PU;PR100,100;SP1;ESC%E;SP1;PR;PD500,0;", job.CommandText);
        Assert.EndsWith("PD0,-500;PU;PG;", job.CommandText);
        // No machine X offset: the corners are where they are on the page, measured from the head.
        Assert.Equal([.. Square], job.CutPoints(1));
    }

    [Fact]
    public void An_ordinary_job_starts_absolute()
    {
        JobWriter writer = new(500, "Job", TwoPens);
        writer.CutPath(1, Square);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.False(job.StartsRelative);
    }

    [Fact]
    public void Relative_start_with_fill_work_is_refused()
    {
        JobWriter writer = new(500, "Job", TwoPens, new JobOptions { RelativeStart = true });

        Assert.Throws<InvalidOperationException>(() => writer.FillRect(1, 100, 100, 50, 50));
    }

    [Fact]
    public void Relative_start_with_a_park_is_refused()
    {
        JobWriter writer = new(500, "Job", TwoPens, new JobOptions { RelativeStart = true });
        writer.CutPath(1, Square);

        Assert.Throws<InvalidOperationException>(() => writer.Finish(700));
    }

    // ---- a 17th pen ----

    [Fact]
    public void Seventeen_header_pairs_decode_and_SP17_is_allowed()
    {
        PenSetting strong = new(100, 90);
        JobWriter writer = new(500, "Job", TwoPens, new JobOptions { ExtraHeaderPens = [strong] });
        writer.CutPath(17, Square);
        writer.CutPath(1, Square);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(17, job.Pens.Count);
        Assert.Equal(strong, job.Pens[16]);
        Assert.Equal(TwoPens[0], job.Pens[0]);
        Assert.Equal([17, 17, 1], job.PenSelections);                  // cut-only start selects twice
        Assert.Equal(4, job.CutsFor(17).Count());
    }

    [Fact]
    public void SP17_is_refused_without_an_extra_pen()
    {
        JobWriter writer = new(500, "Job", TwoPens);

        Assert.Throws<ArgumentOutOfRangeException>(() => writer.CutPath(17, Square));
    }

    [Fact]
    public void SP18_is_refused_with_one_extra_pen()
    {
        JobWriter writer = new(500, "Job", TwoPens, new JobOptions { ExtraHeaderPens = [new(100, 90)] });

        Assert.Throws<ArgumentOutOfRangeException>(() => writer.CutPath(18, Square));
    }

    // ---- settings changed partway through ----

    [Theory]
    [InlineData(1)]
    [InlineData(16)]
    public void Redefining_pens_mid_job_writes_that_many_pairs(int count)
    {
        PenSetting strong = new(100, 90);
        JobWriter writer = new(500, "Job", TwoPens);
        writer.CutPath(1, Square);
        writer.RedefinePens(Enumerable.Repeat(strong, count).ToArray());
        writer.CutPath(1, Square.Select(p => new PixelPoint(p.X + 1000, p.Y)).ToArray());
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        Assert.Equal(16, job.Pens.Count);                               // the header is unchanged
        List<PenSetting> block = Assert.Single(job.Redefinitions);
        Assert.Equal(count, block.Count);
        Assert.All(block, pen => Assert.Equal(strong, pen));
        Assert.Contains("PD0,-500;PU;VS100;FS90;", job.CommandText);
        Assert.Equal([1, 1, 1], job.PenSelections);                     // the pen is selected again after
        Assert.Equal(8, job.CutsFor(1).Count());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(17)]
    public void Redefining_any_other_number_of_pairs_is_refused(int count)
    {
        JobWriter writer = new(500, "Job", TwoPens);
        writer.CutPath(1, Square);

        Assert.Throws<ArgumentException>(() => writer.RedefinePens(Enumerable.Repeat(new PenSetting(100, 90), count).ToArray()));
    }

    [Fact]
    public void Redefining_pens_before_the_line_part_is_refused()
    {
        JobWriter writer = new(500, "Job", TwoPens);
        writer.FillRect(1, 100, 100, 50, 50);

        Assert.Throws<InvalidOperationException>(() => writer.RedefinePens([new PenSetting(100, 90)]));
    }

    // ---- shape probes ----

    [Theory]
    [MemberData(nameof(AllProbes))]
    public void Every_probe_decodes_as_a_probe(ShapeProbe probe)
    {
        JobWriter writer = new(500, "Job", TwoPens);
        writer.CutPath(1, Square);
        writer.Probe(probe, 2, new PixelPoint(1000, 300), 250);
        DecodedJob job = JobDecoder.Decode(writer.Finish(null));

        string expected = probe switch
        {
            ShapeProbe.Circle => "CI250",
            ShapeProbe.ArcAbsolute => "AA1740,300,90",                  // centre 250 px right, machine X (+490)
            ShapeProbe.ArcRelative => "AR250,0,90",
            ShapeProbe.RectangleAbsolute => "EA1740,550",
            ShapeProbe.RectangleRelative => "ER250,250",
            ShapeProbe.Wedge => "EW250,0,90",
            ShapeProbe.BezierAbsolute => "BZ1490,162,1602,50,1740,50",  // 0.5523 x 250 = 138
            ShapeProbe.BezierRelative => "BR0,-138,112,-250,250,-250",
            _ => throw new ArgumentOutOfRangeException(nameof(probe)),
        };
        Assert.Equal([expected], job.Probes);
        Assert.Equal(4, job.CutsFor(1).Count());                        // the control square is intact
        Assert.Equal(2, job.PenSelections[^1]);

        bool pendsDown = probe is not (ShapeProbe.RectangleAbsolute or ShapeProbe.RectangleRelative);
        string start = pendsDown ? "PD;" : "";
        Assert.Contains($"PR;PU900,200;SP2;{start}{expected};PU;PA1490,300;PR;", job.CommandText);
    }

    [Fact]
    public void A_probe_is_followed_by_an_absolute_move_back()
    {
        JobWriter writer = new(500, "Job", TwoPens);
        writer.CutPath(1, Square);
        writer.Probe(ShapeProbe.Circle, 1, new PixelPoint(1000, 300), 250);
        writer.CutPath(1, [(1000, 300), (1100, 300)]);                  // starts right where the probe was
        writer.CutPath(1, [(1200, 300), (1300, 300)]);
        DecodedJob job = JobDecoder.Decode(writer.Finish(700));

        int probeAt = job.Commands.IndexOf("CI250");
        Assert.Equal(["PU", "PA1490,300", "PR", "PD100,0"], job.Commands.GetRange(probeAt + 1, 4));
        Assert.Equal(new CutSegment(new PixelPoint(1490, 300), new PixelPoint(1590, 300), 1), job.CutsFor(1).ElementAt(4));
        Assert.Equal(new PixelPoint(700 + 490, 1), job.End);
    }

    [Fact]
    public void The_decoder_refuses_a_relative_move_after_a_probe()
    {
        byte[] job = Encoding.Latin1.GetBytes(
            "\x1b%NJob\x1bIN;" + string.Concat(Enumerable.Repeat("VS500;FS0;", 16)) +
            "RS65535;PIAuto;IP0,0,2032,2032;SC0,500,0,500;PU;PA600,100;SP1;\x1b%E;SP1;PR;PD;CI250;PU;PR;PU100,0;PG;");

        Assert.Throws<InvalidDataException>(() => JobDecoder.Decode(job));
    }

    [Fact]
    public void Probes_are_refused_after_a_relative_start()
    {
        JobWriter writer = new(500, "Job", TwoPens, new JobOptions { RelativeStart = true });
        writer.CutPath(1, Square);

        Assert.Throws<InvalidOperationException>(() => writer.Probe(ShapeProbe.Circle, 1, new PixelPoint(1000, 300), 250));
    }

    [Fact]
    public void Default_options_still_write_the_same_bytes()
    {
        JobOptions spelledOut = new() { RelativeStart = false, ExtraHeaderPens = [] };

        byte[] withNull = CutAndFill(null);

        Assert.Equal(withNull, CutAndFill(JobOptions.Default));
        Assert.Equal(withNull, CutAndFill(spelledOut));
    }

    private static byte[] CutAndFill(JobOptions? options)
    {
        JobWriter writer = new(500, "Job", TwoPens, options);
        writer.FillRect(2, 100, 100, 50, 50);
        writer.CutPath(1, Square);
        return writer.Finish(700);
    }
}
