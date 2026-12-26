using MercuryLaser.Machine;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Tests.Sim;

public class MoveProfileTests
{
    [Theory]
    [InlineData(500, 533)]
    [InlineData(5, 1067)]       // too short to reach full speed
    [InlineData(0.05, 100)]
    public void Distance_and_time_are_each_others_reverse(double length, double speed)
    {
        MoveProfile profile = new(length, speed, MotionPlanner.EngravingAcceleration);

        for (int i = 0; i <= 10; i++) Assert.Equal(length * i / 10, profile.DistanceAt(profile.SecondsAt(length * i / 10)), 9);
        Assert.True(profile.Seconds >= length / speed);
    }

    [Fact]
    public void A_smooth_curve_is_not_slowed_at_each_piece_but_a_corner_is()
    {
        static double Seconds(params (int X, int Y)[] points)
        {
            JobWriter writer = new(500, "Path", [new PenSetting(1000, 50)]);
            writer.CutPath(1, [.. points]);
            JobRun run = JobInterpreter.Read(writer.Finish(null), SettingPlaces.AtPowerOn, JobInterpreter.Home, new LaserBeliefs());
            return run.Steps.Where(s => s.Kind == MotionKind.Cut).Sum(s => s.EndSeconds - s.StartSeconds);
        }

        double straight = Seconds((1000, 1000), (3000, 1000));
        Assert.Equal(straight, Seconds((1000, 1000), (2000, 1000), (3000, 1000)), 6);
        Assert.True(Seconds((1000, 1000), (2000, 1000), (2000, 2000)) > straight);
    }
}
