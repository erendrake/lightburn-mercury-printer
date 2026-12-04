namespace MercuryLaser.LightBurn.Api;

/// <summary>
/// What LightBurn says about the machine (its "device") it is set up for, exactly as
/// reported. <see cref="MachineSetupCheck"/> decides what the numbers mean.
/// </summary>
/// <param name="Name">The device's name in LightBurn. Empty if LightBurn did not give one.</param>
/// <param name="Width">Width of LightBurn's working area as reported, or null if it was not reported.</param>
/// <param name="Height">Height of the working area as reported, or null.</param>
/// <param name="DistanceUnits">
/// The distance units LightBurn says the person works in ("mm", "in"). Empty if not reported.
/// LightBurn 2.2.02 reports the working area in millimetres whatever this says.
/// </param>
public sealed record LightBurnDeviceInfo(string Name, double? Width, double? Height, string DistanceUnits = "");
