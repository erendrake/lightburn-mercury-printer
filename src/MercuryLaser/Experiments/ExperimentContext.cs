using MercuryLaser.Configuration;

namespace MercuryLaser.Experiments;

/// <summary>Everything a step needs to build its job.</summary>
/// <param name="Settings">The laser settings in use.</param>
/// <param name="Values">The parameter values, defaults plus Chris's overrides.</param>
/// <param name="Stamp">The stamp artwork, for stamp experiments only.</param>
public sealed record ExperimentContext(LaserSettings Settings, ExperimentValues Values, StampInput? Stamp = null);
