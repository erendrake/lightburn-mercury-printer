using MercuryLaser.Configuration;

namespace MercuryLaser.LightBurn.Api;

/// <summary>
/// Works out which file to load by asking LightBurn what it has open, and checks the
/// machine LightBurn is set up for while it is there. All the decisions and wording live
/// here so the window only has to show the result.
/// </summary>
public sealed class LightBurnFollower(LightBurnApiClient api)
{
    /// <param name="secret">The secret from pairing.</param>
    /// <param name="searchFolders">Where to look if LightBurn gives a name without a folder.</param>
    /// <param name="settings">
    /// The settings LightBurn's machine has to match. Pass null to skip that check
    /// (for example when the settings file cannot be read).
    /// </param>
    public FollowUpdate Check(string secret, IEnumerable<string?> searchFolders, LaserSettings? settings)
    {
        OpenProjectInfo project;
        try
        {
            project = api.GetOpenProject(secret);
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

        string? setupProblem = settings is null ? null : MachineSetupCheck.Problem(project.Device, settings);

        if (string.IsNullOrWhiteSpace(project.FileName))
        {
            string message = project.ShapeCount == 0
                ? "Nothing is open in LightBurn."
                : "The drawing in LightBurn has not been saved yet. Save it there first.";
            return new FollowUpdate(FollowState.NothingSaved, null, project.Modified, message, setupProblem);
        }

        string? path = OpenFileLocator.Find(project.FileName, searchFolders);
        if (path is null)
        {
            return new FollowUpdate(FollowState.FileNotFound, null, project.Modified,
                $"LightBurn has \"{Path.GetFileName(project.FileName)}\" open, but its folder is not known here. " +
                "Open it once with the Open button.", setupProblem);
        }

        string name = Path.GetFileName(path);
        return new FollowUpdate(FollowState.FileFound, path, project.Modified,
            project.Modified
                ? $"LightBurn has unsaved changes to {name}. Save there to include them."
                : $"Following LightBurn: {name}",
            setupProblem);
    }
}
