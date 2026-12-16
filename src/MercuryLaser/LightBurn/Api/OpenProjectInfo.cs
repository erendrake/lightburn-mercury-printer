using MercuryLaser.Conversion;

namespace MercuryLaser.LightBurn.Api;

/// <summary>What LightBurn says about the drawing it has open right now.</summary>
/// <param name="FileName">
/// The "filename" LightBurn reports. Empty for a drawing that has never been saved.
/// LightBurn's documentation does not say whether this is a full path or only a name,
/// so <see cref="OpenFileLocator"/> copes with both.
/// </param>
/// <param name="Modified">True when LightBurn has changes that are not saved to the file yet.</param>
/// <param name="ShapeCount">How many shapes the drawing holds.</param>
/// <param name="Device">The machine LightBurn is set up for, or null if LightBurn said nothing about it.</param>
/// <param name="Units">The units named in the project's "units", or null if it names none we know.</param>
public sealed record OpenProjectInfo(
    string FileName, bool Modified, int ShapeCount, LightBurnDeviceInfo? Device = null, DisplayUnits? Units = null);
