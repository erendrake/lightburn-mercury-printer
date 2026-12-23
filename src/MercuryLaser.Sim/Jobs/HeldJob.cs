namespace MercuryLaser.Sim.Jobs;

/// <summary>A job in the laser's memory, waiting for Start.</summary>
/// <param name="Name">The name from the job itself (ESC %N), which is what the real panel lists.</param>
/// <param name="Bytes">The job as it arrived.</param>
public sealed record HeldJob(string Name, byte[] Bytes)
{
    /// <summary>What the screen says about it.</summary>
    public JobHeader Header { get; } = JobHeader.Of(Bytes);
}
