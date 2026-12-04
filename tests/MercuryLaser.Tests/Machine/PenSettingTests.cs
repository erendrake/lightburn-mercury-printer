using MercuryLaser.Machine;

namespace MercuryLaser.Tests.Machine;

public class PenSettingTests
{
    [Theory]
    [InlineData(50, 50, 500, 50)]       // the old driver's defaults: VS500;FS50
    [InlineData(100, 100, 1000, 100)]
    [InlineData(2, 100, 20, 100)]
    [InlineData(0.1, 0, 1, 0)]
    [InlineData(12.34, 33.6, 123, 34)]  // speed to the nearest 0.1, power to the nearest whole
    public void FromPercent_converts_to_job_units(double speed, double power, int speedTenths, int powerPercent)
    {
        Assert.Equal(new PenSetting(speedTenths, powerPercent), PenSetting.FromPercent(speed, power));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(250, 1000)]
    public void FromPercent_keeps_speed_within_what_the_laser_accepts(double speed, int speedTenths)
    {
        Assert.Equal(speedTenths, PenSetting.FromPercent(speed, 10).SpeedTenths);
    }

    [Fact]
    public void Unused_pens_have_zero_power()
    {
        Assert.Equal(0, PenSetting.Unused.PowerPercent);
    }
}
