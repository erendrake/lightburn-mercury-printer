using MercuryLaser.Geometry;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Sim.Jobs;

/// <summary>Everything one job will make the laser do, worked out when Start is pressed.</summary>
/// <param name="Name">The name in the job.</param>
/// <param name="Steps">Every move, in order, with its place in time.</param>
/// <param name="PlacesAtEnd">The 16 setting places after the job. They carry on into the next one.</param>
/// <param name="End">Where the head is left.</param>
/// <param name="Notes">What is wrong with the job, and where the simulator had to guess.</param>
public sealed record JobRun(string Name, IReadOnlyList<MotionStep> Steps, SettingPlaces PlacesAtEnd, Point2 End, IReadOnlyList<RunNote> Notes)
{
    public double Seconds => Steps.Count == 0 ? 0 : Steps[^1].EndSeconds;
}
