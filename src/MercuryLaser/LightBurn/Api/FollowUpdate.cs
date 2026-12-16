using MercuryLaser.Conversion;

namespace MercuryLaser.LightBurn.Api;

/// <summary>What one look at LightBurn found, ready to show.</summary>
/// <param name="State">What happened.</param>
/// <param name="FilePath">Full path of the open file. Only set for <see cref="FollowState.FileFound"/>.</param>
/// <param name="HasUnsavedChanges">LightBurn has changes that the file on disk does not.</param>
/// <param name="Message">One line for the person at the PC.</param>
/// <param name="SetupProblem">
/// What is wrong with the machine set up in LightBurn, from <see cref="MachineSetupCheck"/>.
/// Null when nothing is known to be wrong.
/// </param>
/// <param name="Units">The units LightBurn shows speeds and distances in. Null when LightBurn did not say.</param>
public sealed record FollowUpdate(
    FollowState State, string? FilePath, bool HasUnsavedChanges, string Message, string? SetupProblem = null,
    DisplayUnits? Units = null);
