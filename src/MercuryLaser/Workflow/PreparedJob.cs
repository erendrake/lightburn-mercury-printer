using MercuryLaser.Configuration;
using MercuryLaser.Conversion;

namespace MercuryLaser.Workflow;

/// <summary>A job read from the drawing just now, and the settings it was made with and will be sent with.</summary>
public sealed record PreparedJob(LaserSettings Settings, LaserJob Job);
