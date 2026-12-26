using MercuryLaser.Configuration;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments;

/// <summary>Everything a step needs to build its job.</summary>
/// <param name="Settings">The laser settings in use.</param>
/// <param name="Values">The parameter values, defaults plus Chris's overrides.</param>
/// <param name="Stamp">The stamp artwork, for stamp experiments only.</param>
public sealed record ExperimentContext(LaserSettings Settings, ExperimentValues Values, StampInput? Stamp = null)
{
    /// <summary>
    /// How far dad dragged the experiment from its usual place at the front left, in millimetres:
    /// right, and toward the front. The same for every step, so all of them move as one group.
    /// </summary>
    public Point2 MoveMm { get; init; } = new(0, 0);
}
