namespace MercuryLaser.Sim.Laser;

/// <summary>A speed or power set with the panel's keys, on top of what the job says. Null: not changed.</summary>
/// <param name="SpeedTenths">In 0.1%, as in the job.</param>
public sealed record PanelChange(int? SpeedTenths = null, int? PowerPercent = null)
{
    public static PanelChange None { get; } = new();

    public bool IsNone => SpeedTenths is null && PowerPercent is null;
}
