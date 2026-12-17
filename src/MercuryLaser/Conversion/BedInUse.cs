namespace MercuryLaser.Conversion;

/// <summary>The bed in use: the settings' size, never more than the head can reach.</summary>
/// <param name="WidthMm">Width, from the home corner.</param>
/// <param name="DepthMm">Depth, back to front.</param>
internal sealed record BedInUse(double WidthMm, double DepthMm);
