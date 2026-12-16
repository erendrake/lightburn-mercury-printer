using MercuryLaser.Configuration;
using MercuryLaser.Conversion;

namespace MercuryLaser.LightBurn.Api;

/// <summary>
/// Works out which file to load by asking LightBurn what it has open, and checks the
/// machine LightBurn is set up for while it is there. All the decisions and wording live
/// here so the window only has to show the result.
/// </summary>
/// <param name="api">The connection to LightBurn.</param>
/// <param name="countLightBurnWindows">
/// How many LightBurn windows are open. The apps pass <see cref="LightBurnWindows.Count"/>;
/// tests pass a fixed number so they do not depend on what is running.
/// </param>
public sealed class LightBurnFollower(LightBurnApiClient api, Func<int> countLightBurnWindows)
{
    /// <summary>What to tell the person when more than one LightBurn window is open.</summary>
    public static string SeveralWindowsMessage(int count) =>
        $"{count} LightBurn windows are open. Laser Send can't tell which drawing you mean, so nothing can be sent. " +
        "Close all but one.";

    /// <param name="secret">The secret from pairing.</param>
    /// <param name="searchFolders">Where to look if LightBurn gives a name without a folder.</param>
    /// <param name="settings">
    /// The settings LightBurn's machine has to match. Pass null to skip that check
    /// (for example when the settings file cannot be read).
    /// </param>
    public FollowUpdate Check(string secret, IEnumerable<string?> searchFolders, LaserSettings? settings)
    {
        // Checked before asking LightBurn anything: with two windows open, whichever one
        // answers is not necessarily the one the person is looking at.
        int windows = countLightBurnWindows();
        if (windows > 1) return new FollowUpdate(FollowState.SeveralWindows, null, false, SeveralWindowsMessage(windows));

        OpenProjectInfo project;
        DisplayUnits? units;
        try
        {
            project = api.GetOpenProject(secret);
            units = api.GetUnits(secret) ?? project.Units;
        }
        catch (LightBurnApiException e)
        {
            FollowState state = e.Problem switch
            {
                LightBurnApiProblem.NotRunning => FollowState.NotRunning,
                LightBurnApiProblem.NotAuthorized => FollowState.NotAuthorized,
                _ => FollowState.Failed,
            };
            return new FollowUpdate(state, null, false, e.Message);
        }

        string? setupProblem = settings is null ? null : MachineSetupCheck.Problem(project.Device, settings, units?.Distance);

        if (string.IsNullOrWhiteSpace(project.FileName))
        {
            string message = project.ShapeCount == 0
                ? "Nothing is open in LightBurn."
                : "The drawing in LightBurn has not been saved yet. Save it there first.";
            return new FollowUpdate(FollowState.NothingSaved, null, project.Modified, message, setupProblem, units);
        }

        string? path = OpenFileLocator.Find(project.FileName, searchFolders);
        if (path is null)
        {
            return new FollowUpdate(FollowState.FileNotFound, null, project.Modified,
                $"LightBurn has \"{Path.GetFileName(project.FileName)}\" open, but its folder is not known here. " +
                "Open it once with the Open button.", setupProblem, units);
        }

        string name = Path.GetFileName(path);
        return new FollowUpdate(FollowState.FileFound, path, project.Modified,
            project.Modified
                ? $"LightBurn has unsaved changes to {name}. Save there to include them."
                : $"Following LightBurn: {name}",
            setupProblem, units);
    }
}
