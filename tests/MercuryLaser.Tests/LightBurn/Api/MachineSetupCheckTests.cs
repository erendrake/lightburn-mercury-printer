using MercuryLaser.Configuration;
using MercuryLaser.LightBurn.Api;

namespace MercuryLaser.Tests.LightBurn.Api;

public class MachineSetupCheckTests
{
    private static readonly LaserSettings Settings = new();     // the Mercury's table: 635 x 458 mm

    private static string? Problem(double? width, double? height, string name = "Mercury", string units = "mm") =>
        MachineSetupCheck.Problem(new LightBurnDeviceInfo(name, width, height, units), Settings);

    [Fact]
    public void The_Mercurys_own_table_size_is_right()
    {
        Assert.Null(Problem(635, 458));
    }

    [Theory]
    [InlineData("in")]
    [InlineData("mm")]
    [InlineData("")]
    [InlineData("cm")]
    public void The_size_is_read_as_millimetres_whatever_units_LightBurn_names(string units)
    {
        // The real case: Chris's LightBurn 2.2.02 reported 635 x 458 with units "in". The first
        // version of this check multiplied by 25.4 and called a correct machine wrong.
        Assert.Null(Problem(635, 458, name: "Murcury", units: units));
    }

    [Theory]
    [InlineData(25.0, 18.03, "in")]
    [InlineData(25.0, 18.0, "inch")]
    [InlineData(25.0, 18.03, "Inches")]
    public void A_size_that_is_right_in_inches_is_accepted_when_LightBurn_says_it_works_in_inches(double width, double height, string units)
    {
        Assert.Null(Problem(width, height, units: units));
    }

    [Theory]
    [InlineData(25.0, 18.03, "mm")]     // 25 x 18 mm is not this laser
    [InlineData(25.0, 18.03, "")]
    [InlineData(300.0, 200.0, "in")]    // wrong whichever way it is read
    [InlineData(12.0, 8.0, "in")]
    public void The_inch_reading_does_not_excuse_a_wrong_size(double width, double height, string units)
    {
        Assert.NotNull(Problem(width, height, units: units));
    }

    [Theory]
    [InlineData(635.0, 457.2)]      // 25 x 18 inches, rounded
    [InlineData(634.2, 458.9)]
    [InlineData(636.0, 457.0)]      // exactly on the tolerance
    public void A_size_within_a_millimetre_is_treated_as_right(double width, double height)
    {
        Assert.Null(Problem(width, height));
    }

    [Theory]
    [InlineData(300, 200)]          // a small diode laser
    [InlineData(458, 635)]          // width and height swapped
    [InlineData(635, 460)]          // one side out by 2 mm
    [InlineData(637, 458)]
    [InlineData(0, 0)]
    public void Any_other_size_is_a_problem(double width, double height)
    {
        Assert.NotNull(Problem(width, height));
    }

    [Fact]
    public void The_message_names_the_machine_both_sizes_and_where_to_fix_it()
    {
        Assert.Equal(
            "LightBurn's machine \"Diode\" is set to 300 x 200 mm. It should be 25 x 18.03 in (635 x 458 mm), " +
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
        Assert.Contains("It should be 11.81 x 7.87 in (300 x 200 mm)", MachineSetupCheck.Problem(new LightBurnDeviceInfo("Mercury", 635, 458), settings));
    }

    [Fact]
    public void What_cannot_be_checked_is_not_called_a_problem()
    {
        Assert.Null(MachineSetupCheck.Problem(null, Settings));
        Assert.Null(Problem(null, null));
        Assert.Null(Problem(635, null));
        Assert.Null(Problem(null, 458));
    }
}
