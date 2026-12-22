using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Machine;

/// <summary>A job that works at power 0 never reaches the laser, which would burn there anyway.</summary>
public class ZeroPowerCheckTests
{
    private static byte[] Job(string header, string work) =>
        Encoding.Latin1.GetBytes($"\x1b%NJob\x1bIN;{header}RS65535;PU;PA600,100;\x1b%E;{work}PG;");

    private static string Pairs(params int[] powers) =>
        string.Concat(powers.Concat(Enumerable.Repeat(0, 16 - powers.Length)).Select(p => $"VS100;FS{p};"));

    [Fact]
    public void Unused_settings_at_0_are_fine() =>
        Assert.Null(ZeroPowerCheck.Problem(Job(Pairs(10, 20), "SP1;PD100,0;SP2;PD100,0;PU;")));

    [Fact]
    public void Working_with_a_setting_at_0_is_refused() =>
        Assert.Equal(ZeroPowerCheck.Refusal, ZeroPowerCheck.Problem(Job(Pairs(10), "SP1;PD100,0;SP2;PD100,0;PU;")));

    [Fact]
    public void Settings_sent_again_partway_are_the_ones_that_count()
    {
        Assert.NotNull(ZeroPowerCheck.Problem(Job(Pairs(10), $"SP1;PD100,0;PU;{Pairs(0)}SP1;PD100,0;PU;")));
        Assert.Null(ZeroPowerCheck.Problem(Job(Pairs(10), $"SP1;PD100,0;PU;{Pairs(0, 10)}SP2;PD100,0;PU;")));
    }

    [Fact]
    public void Engraving_at_0_is_refused_too()
    {
        JobWriter writer = new(500, "Job", [new PenSetting(500, 0)]);
        writer.FillRect(1, 100, 100, 200, 20);
        Assert.NotNull(ZeroPowerCheck.Problem(writer.Finish(null)));
    }

    [Fact]
    public void A_refused_job_is_never_put_on_the_wire()
    {
        int calls = 0;
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => JobSender.Send(
            new LaserSettings { SendMethod = SendMethod.Raw }, Job(Pairs(0), "SP1;PD100,0;PU;"), null, RetryPlan.Once, (_, _) => calls++));
        Assert.Equal(ZeroPowerCheck.Refusal, error.Message);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void The_job_builder_refuses_work_at_0_but_not_an_idle_setting()
    {
        PenWork work = new() { Name = "Work", Detail = "Line", Power = 20, Speed = 10 };
        work.Cuts.Add([new Point2(700, 700), new Point2(900, 700)]);
        PenWork idle = new() { Name = "Idle", Detail = "Line", Power = 0, Speed = 10 };
        Assert.NotEmpty(JobBuilder.Build(new LaserSettings(), "Job", [work, idle], [], allowMove: false).Bytes);

        idle.Cuts.Add([new Point2(700, 800), new Point2(900, 800)]);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            JobBuilder.Build(new LaserSettings(), "Job", [work, idle], [], allowMove: false));
        Assert.StartsWith("\"Idle\" has its power at 0", error.Message);
    }

    [Theory]
    [InlineData("captured-job.bin")]
    [InlineData("ramp-3d-p50.bin")]
    [InlineData("ramp-3d-p100.bin")]
    [InlineData("ramp-stamp-p50.bin")]
    public void The_old_drivers_own_jobs_pass(string file) => Assert.Null(ZeroPowerCheck.Problem(TestFiles.Read(file)));
}
