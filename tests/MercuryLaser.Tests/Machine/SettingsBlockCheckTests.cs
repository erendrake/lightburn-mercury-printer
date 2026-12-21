using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Machine;
using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Machine;

/// <summary>A job whose settings are not in full sets of 16 never reaches the laser.</summary>
public class SettingsBlockCheckTests
{
    private static byte[] Job(int header, int partway = 0, string rest = "") => Encoding.Latin1.GetBytes(
        "\x1b%NVS1;FS1;\x1bIN;" + Pairs(header) + "RS65535;PU;PA600,100;SP1;\x1b%E;SP1;PR;PD100,0;PU;" + Pairs(partway) + rest + "SP1;PD100,0;PU;PG;");

    private static string Pairs(int count) => string.Concat(Enumerable.Repeat("VS100;FS10;", count));

    [Theory]
    [InlineData(16, 0)]
    [InlineData(16, 16)]
    [InlineData(16, 32)]
    [InlineData(0, 0)]
    public void Full_sets_pass(int header, int partway) => Assert.Null(SettingsBlockCheck.Problem(Job(header, partway)));

    [Theory]
    [InlineData(17, 0)]
    [InlineData(15, 0)]
    [InlineData(16, 1)]
    [InlineData(16, 15)]
    [InlineData(17, 15)]
    public void Anything_else_is_refused(int header, int partway) =>
        Assert.Equal(SettingsBlockCheck.Refusal, SettingsBlockCheck.Problem(Job(header, partway)));

    [Fact]
    public void A_lone_speed_is_refused() => Assert.NotNull(SettingsBlockCheck.Problem(Job(16, 0, "VS100;")));

    [Fact]
    public void Bytes_inside_an_engraved_row_are_not_taken_for_settings()
    {
        byte[] row = Encoding.Latin1.GetBytes("\x1b*b6W;VS10;");
        Assert.Null(SettingsBlockCheck.Problem([.. Job(16), .. row]));
    }

    [Fact]
    public void A_refused_job_is_never_put_on_the_wire()
    {
        int calls = 0;
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            JobSender.Send(new LaserSettings { SendMethod = SendMethod.Raw }, Job(17), null, RetryPlan.Once, (_, _) => calls++));
        Assert.Equal(SettingsBlockCheck.Refusal, error.Message);
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData("captured-job.bin")]
    [InlineData("ramp-3d-p50.bin")]
    [InlineData("ramp-3d-p100.bin")]
    [InlineData("ramp-stamp-p50.bin")]
    public void The_old_drivers_own_jobs_pass(string file) => Assert.Null(SettingsBlockCheck.Problem(TestFiles.Read(file)));
}
