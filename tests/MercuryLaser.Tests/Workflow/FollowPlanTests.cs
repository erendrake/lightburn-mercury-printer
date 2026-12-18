using MercuryLaser.Conversion;
using MercuryLaser.LightBurn.Api;
using MercuryLaser.Tests.Support;
using MercuryLaser.Workflow;

namespace MercuryLaser.Tests.Workflow;

public sealed class FollowPlanTests : IDisposable
{
    private static readonly DateTime Saved = new(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DisplayUnits Inches = new(SpeedUnit.InchesPerSecond, DistanceUnit.Inches);

    private readonly TempFolder _folder = new();
    private readonly string _sign;

    public FollowPlanTests()
    {
        _sign = _folder.File("sign.lbrn2");
        File.WriteAllText(_sign, "drawing");
        File.SetLastWriteTimeUtc(_sign, Saved);
    }

    public void Dispose() => _folder.Dispose();

    private FollowUpdate Found(bool unsaved = false, DisplayUnits? units = null) =>
        new(FollowState.FileFound, _sign, unsaved, "Following LightBurn: sign.lbrn2", Units: units);

    private static FollowUpdate Other(FollowState state) => new(state, null, false, "Something to say.");

    [Fact]
    public void Another_file_in_LightBurn_is_opened()
    {
        Assert.Equal(FollowAction.Open, FollowPlan.For(Found(), null, default, null).Action);
        Assert.Equal(FollowAction.Open, FollowPlan.For(Found(), _folder.File("other.lbrn2"), Saved, null).Action);
    }

    [Fact]
    public void The_same_file_is_left_alone_until_it_is_saved_again()
    {
        Assert.Equal(FollowAction.None, FollowPlan.For(Found(), _sign, Saved, null).Action);
        Assert.Equal(FollowAction.None, FollowPlan.For(Found(), _sign.ToUpperInvariant(), Saved, null).Action);

        File.SetLastWriteTimeUtc(_sign, Saved.AddMinutes(1));

        Assert.Equal(FollowAction.Open, FollowPlan.For(Found(), _sign, Saved, null).Action);
    }

    [Fact]
    public void New_units_show_the_same_file_again_and_are_kept()
    {
        FollowPlan plan = FollowPlan.For(Found(units: Inches), _sign, Saved, DisplayUnits.Default);

        Assert.Equal(FollowAction.ShowAgain, plan.Action);
        Assert.Equal(Inches, plan.NewUnits);
        Assert.Null(FollowPlan.For(Found(units: Inches), _sign, Saved, Inches).NewUnits);
    }

    [Fact]
    public void Unsaved_changes_are_noted_and_not_called_well()
    {
        FollowPlan plan = FollowPlan.For(Found(unsaved: true), _sign, Saved, null);

        Assert.True(plan.UnsavedChanges);
        Assert.False(plan.AllIsWell);
        Assert.True(FollowPlan.For(Found(), _sign, Saved, null).AllIsWell);
    }

    [Fact]
    public void Several_windows_block_sending_and_nothing_else_does()
    {
        foreach (FollowState state in Enum.GetValues<FollowState>())
        {
            string? expected = state == FollowState.SeveralWindows ? "Something to say." : null;
            Assert.Equal(expected, FollowPlan.For(Other(state), _sign, Saved, null).BlockReason);
        }
    }

    [Fact]
    public void A_forgotten_permission_is_dropped()
    {
        Assert.Equal(FollowAction.ForgetPermission, FollowPlan.For(Other(FollowState.NotAuthorized), _sign, Saved, null).Action);
    }

    [Theory]
    [InlineData(FollowState.FileFound, true)]
    [InlineData(FollowState.NothingSaved, true)]
    [InlineData(FollowState.FileNotFound, true)]
    [InlineData(FollowState.NotRunning, false)]
    [InlineData(FollowState.SeveralWindows, false)]
    [InlineData(FollowState.NotAuthorized, false)]
    [InlineData(FollowState.Failed, false)]
    public void Only_a_real_answer_replaces_what_is_known_about_the_machine(FollowState state, bool answered)
    {
        Assert.Equal(answered, FollowPlan.For(Other(state), _sign, Saved, null).MachineAnswered);
    }
}
