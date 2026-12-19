using MercuryLaser.Conversion;
using MercuryLaser.LightBurn.Api;

namespace MercuryLaser.Workflow;

/// <summary>What one look at LightBurn means for the window. The window only carries it out.</summary>
/// <param name="Action">What to do with the drawing.</param>
/// <param name="NewUnits">LightBurn's units when they are not the ones in use, to keep from now on. Null when nothing changed.</param>
/// <param name="UnsavedChanges">LightBurn has changes to the drawing that are not in the file.</param>
/// <param name="BlockReason">Why nothing may be sent until this is put right, or null.</param>
/// <param name="AllIsWell">Following, and everything is saved.</param>
/// <param name="MachineAnswered">
/// LightBurn told us about its machine, so what is known about it can be replaced. When it did
/// not answer, the last verdict stands: the file was still drawn on that machine.
/// </param>
public sealed record FollowPlan(
    FollowAction Action, DisplayUnits? NewUnits, bool UnsavedChanges, string? BlockReason, bool AllIsWell, bool MachineAnswered)
{
    /// <param name="update">What the look at LightBurn found.</param>
    /// <param name="openPath">The file on screen, or null.</param>
    /// <param name="openFileTime">When that file was last saved (UTC), as it was when it was read.</param>
    /// <param name="unitsInUse">The units sizes and speeds are shown in now, or null if LightBurn never said.</param>
    public static FollowPlan For(FollowUpdate update, string? openPath, DateTime openFileTime, DisplayUnits? unitsInUse)
    {
        bool found = update.State == FollowState.FileFound;
        DisplayUnits? newUnits = update.Units is DisplayUnits units && units != unitsInUse ? units : null;
        return new FollowPlan(
            ActionFor(update, openPath, openFileTime, newUnits is not null),
            newUnits,
            UnsavedChanges: found && update.HasUnsavedChanges,
            BlockReason: update.State == FollowState.SeveralWindows ? update.Message : null,
            AllIsWell: found && !update.HasUnsavedChanges,
            MachineAnswered: update.State is FollowState.FileFound or FollowState.NothingSaved or FollowState.FileNotFound);
    }

    private static FollowAction ActionFor(FollowUpdate update, string? openPath, DateTime openFileTime, bool unitsChanged)
    {
        if (update.State == FollowState.NotAuthorized) return FollowAction.ForgetPermission;
        if (update.State != FollowState.FileFound || update.FilePath is not string path) return FollowAction.None;

        bool sameFile = string.Equals(path, openPath, StringComparison.OrdinalIgnoreCase);
        if (!sameFile || File.GetLastWriteTimeUtc(path) != openFileTime) return FollowAction.Open;
        return unitsChanged ? FollowAction.ShowAgain : FollowAction.None;
    }
}
