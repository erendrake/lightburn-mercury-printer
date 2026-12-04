using MercuryLaser.Machine;

namespace MercuryLaser.Tests.Machine;

public class MercuryMachineTests
{
    [Fact]
    public void XOffset_at_500_dpi_is_the_490_seen_in_the_real_job()
    {
        Assert.Equal(490, MercuryMachine.XOffset(500));
    }

    [Theory]
    [InlineData(1000, 982)]     // 24 mm = 944 px, 1 mm = 39 px, minus 1
    [InlineData(250, 244)]      // 236 + 9 - 1
    [InlineData(200, 194)]      // 188 + 7 - 1
    public void XOffset_follows_the_driver_formula_at_other_resolutions(int dpi, int expected)
    {
        Assert.Equal(expected, MercuryMachine.XOffset(dpi));
    }

    [Fact]
    public void RasterPadBytes_at_speed_50_and_500_dpi_is_the_18_seen_in_the_real_job()
    {
        Assert.Equal(18, MercuryMachine.RasterPadBytes(speedTenths: 500, dpi: 500));
    }

    [Fact]
    public void RasterPadBytes_never_goes_below_the_3_mm_minimum_run_up()
    {
        // 3 mm at 500 DPI is 59 px, which needs 8 bytes.
        Assert.Equal(8, MercuryMachine.RasterPadBytes(speedTenths: 1, dpi: 500));
    }

    [Fact]
    public void RasterPadBytes_at_full_speed_is_21_mm_of_run_up()
    {
        // 21 mm at 500 DPI is 413 px, which needs 52 bytes.
        Assert.Equal(52, MercuryMachine.RasterPadBytes(speedTenths: 1000, dpi: 500));
    }

    [Fact]
    public void RasterPadBytes_grows_with_speed()
    {
        int previous = 0;
        for (int speedTenths = 1; speedTenths <= 1000; speedTenths++)
        {
            int pad = MercuryMachine.RasterPadBytes(speedTenths, 500);
            Assert.True(pad >= previous, $"Pad shrank at speed {speedTenths}.");
            previous = pad;
        }
    }

    [Fact]
    public void RasterPadBytes_scales_with_resolution()
    {
        Assert.True(MercuryMachine.RasterPadBytes(500, 1000) > MercuryMachine.RasterPadBytes(500, 500));
        Assert.True(MercuryMachine.RasterPadBytes(500, 250) < MercuryMachine.RasterPadBytes(500, 500));
    }
}
