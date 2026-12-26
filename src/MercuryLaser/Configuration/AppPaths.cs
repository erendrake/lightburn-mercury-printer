namespace MercuryLaser.Configuration;

/// <summary>
/// Where this program keeps its own files for the person using the computer: what was set on
/// the Settings page, the send log and the diary. Tests pass a temporary folder, so they
/// never touch the real ones.
/// </summary>
/// <param name="Folder">The folder that holds everything.</param>
public sealed record AppPaths(string Folder)
{
    /// <summary>%LocalAppData%\LaserSend on Windows. Installed copies depend on this name: it is where their history is.</summary>
    public static AppPaths Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LaserSend"));

    /// <summary>What was set on the Settings page, and LightBurn's permission (<see cref="LocalState"/>).</summary>
    public string StateFile => Path.Combine(Folder, "state.json");

    /// <summary>The material tests saved as presets, and the last one used.</summary>
    public string MaterialTestsFile => Path.Combine(Folder, "material-tests.json");

    /// <summary>The send log and the last few jobs.</summary>
    public string SentFolder => Path.Combine(Folder, "sent");

    /// <summary>The plain text diary.</summary>
    public string ActivityFile => Path.Combine(SentFolder, "activity.log");
}
