namespace MercuryLaser.LightBurn.Api;

/// <summary>
/// Finds the file LightBurn has open on this computer's disk.
///
/// LightBurn reports a "filename" without saying whether it includes the folder. If it
/// does, that is the answer. If it is only a name, we look for it in the folders the
/// caller suggests, in order, and take the first one that has it.
/// </summary>
public static class OpenFileLocator
{
    /// <param name="reported">The filename from LightBurn.</param>
    /// <param name="searchFolders">Where to look when the name has no folder, most likely first.</param>
    /// <returns>The full path, or null when the file cannot be found.</returns>
    public static string? Find(string reported, IEnumerable<string?> searchFolders)
    {
        if (string.IsNullOrWhiteSpace(reported)) return null;

        if (Path.IsPathRooted(reported))
            return File.Exists(reported) ? Path.GetFullPath(reported) : null;

        string name = Path.GetFileName(reported);
        foreach (string? folder in searchFolders)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
            foreach (string candidate in new[] { name, name + ".lbrn2" })
            {
                string path = Path.Combine(folder, candidate);
                if (File.Exists(path)) return Path.GetFullPath(path);
            }
        }
        return null;
    }

    /// <summary>The places people usually save drawings: Documents, Desktop and Downloads.</summary>
    public static IReadOnlyList<string> UsualFolders()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return
        [
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Path.Combine(home, "Downloads"),
        ];
    }
}
