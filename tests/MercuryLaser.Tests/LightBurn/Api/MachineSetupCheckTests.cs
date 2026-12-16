using MercuryLaser.Configuration;
using MercuryLaser.LightBurn.Api;

namespace MercuryLaser.Tests.LightBurn.Api;

public class MachineSetupCheckTests
{
    private static readonly LaserSettings Settings = new();     // dad's table as measured: 597 x 410 mm

    private static string? Problem(double? width, double? height, string name = "Mercury", string units = "mm") =>
        MachineSetupCheck.Problem(new LightBurnDeviceInfo(name, width, height, units), Settings);

    [Fact]
    public void The_Mercurys_own_table_size_is_right()
    {
        Assert.Null(Problem(597, 410));
    }

    [Theory]
    [InlineData("in")]
    [InlineData("mm")]
    [InlineData("")]
    [InlineData("cm")]
    public void The_size_is_read_as_millimetres_whatever_units_LightBurn_names(string units)
    {
        // The real case: Chris's LightBurn 2.2.02 reported its size in millimetres with units "in"
        // (635 x 458 then, when that was the size in the settings). The first version of this
        // check multiplied by 25.4 and called a correct machine wrong.
        Assert.Null(Problem(597, 410, name: "Murcury", units: units));
    }

    [Theory]
    [InlineData(23.5, 16.14, "in")]
    [InlineData(23.5, 16.14, "inch")]
    [InlineData(23.5, 16.12, "Inches")]
    public void A_size_that_is_right_in_inches_is_accepted_when_LightBurn_says_it_works_in_inches(double width, double height, string units)
    {
        Assert.Null(Problem(width, height, units: units));
    }

    [Theory]
    [InlineData(23.5, 16.0, "mm")]      // 23.5 x 16 mm is not this laser
    [InlineData(23.5, 16.0, "")]
    [InlineData(300.0, 200.0, "in")]    // wrong whichever way it is read
    [InlineData(12.0, 8.0, "in")]
    public void The_inch_reading_does_not_excuse_a_wrong_size(double width, double height, string units)
    {
        Assert.NotNull(Problem(width, height, units: units));
    }

    [Theory]
    [InlineData(597.4, 410.4)]
    [InlineData(596.2, 410.9)]
    [InlineData(597.8, 409.2)]      // just inside the tolerance
    public void A_size_within_a_millimetre_is_treated_as_right(double width, double height)
    {
        Assert.Null(Problem(width, height));
    }

    [Theory]
    [InlineData(300, 200)]          // a small diode laser
    [InlineData(410, 597)]          // width and height swapped
    [InlineData(597, 412)]          // one side out by 2 mm
    [InlineData(599, 410)]
    [InlineData(597, 406)]          // the first ruler reading of the depth, 4 mm short
    [InlineData(635, 458)]          // the old driver's 25 x 18 inches, which the bed is not
    [InlineData(0, 0)]
    public void Any_other_size_is_a_problem(double width, double height)
    {
        Assert.NotNull(Problem(width, height));
    }

    [Fact]
    public void The_message_names_the_machine_both_sizes_and_where_to_fix_it()
    {
        Assert.Equal(
            "LightBurn's machine \"Diode\" is set to 300 x 200 mm. It should be 597 x 410 mm, " +
            "the bed size in Laser Send's Settings, or the work will land in the wrong place. Fix it in LightBurn: Edit, Device Settings.",
            Problem(300, 200, name: "Diode"));
    }

    [Fact]
    public void A_machine_with_no_name_is_still_described()
    {
        Assert.StartsWith("LightBurn's machine is set to 300 x 200 mm.", Problem(300, 200, name: ""));
    }

    [Fact]
    public void The_expected_size_comes_from_the_settings()
    {
        LaserSettings settings = new() { WorkspaceWidthMm = 300, WorkspaceHeightMm = 200 };

        Assert.Null(MachineSetupCheck.Problem(new LightBurnDeviceInfo("Diode", 300, 200), settings));
        Assert.Contains("It should be 300 x 200 mm", MachineSetupCheck.Problem(new LightBurnDeviceInfo("Mercury", 635, 458), settings));
    }

    [Fact]
    public void What_cannot_be_checked_is_not_called_a_problem()
    {
        Assert.Null(MachineSetupCheck.Problem(null, Settings));
        Assert.Null(Problem(null, null));
        Assert.Null(Problem(597, null));
        Assert.Null(Problem(null, 410));
    }
}
