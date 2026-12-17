using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments;

/// <summary>What the stamp experiment needs from the window: the artwork and how to cut it.</summary>
/// <param name="Standing">The artwork, upright.</param>
/// <param name="AngleDegrees">The angle of the stamp's sides.</param>
/// <param name="DepthMm">How deep to engrave.</param>
/// <param name="Mirror">Whether to mirror the artwork.</param>
public sealed record StampInput(MonoBitmap Standing, double AngleDegrees, double DepthMm, bool Mirror);
