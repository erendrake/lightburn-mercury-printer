using System.Text.Json;

namespace MercuryLaser.Configuration;

/// <summary>
/// Things remembered per person on this computer, outside the settings file:
/// LightBurn's permission secret, a few conveniences, where the laser is on this
/// network, and the size of its bed (both set on the window's Settings page). Kept in the user's own application-data
/// folder, never in the repo or beside the program, so a new copy of the program does
/// not lose them.
/// </summary>
public sealed class LocalState
{
    /// <summary>The secret LightBurn gave us when the person allowed access. Treat it like a password.</summary>
    public string? LightBurnSecret { get; set; }

    /// <summary>Whether the window should keep loading whatever LightBurn has open.</summary>
    public bool FollowLightBurn { get; set; }

    /// <summary>The folder of the last file opened, used to find files LightBurn names without a folder.</summary>
    public string? LastFolder { get; set; }

    /// <summary>
    /// The units LightBurn last said it shows speeds in, by LightBurn's API name ("mm/min").
    /// Kept so a file opened without following LightBurn still shows speeds the same way.
    /// </summary>
    public string? LightBurnSpeedUnit { get; set; }

    /// <summary>
    /// The units LightBurn last said it shows distances in, by LightBurn's API name ("mm", "in").
    /// Kept for the same reason as <see cref="LightBurnSpeedUnit"/>.
    /// </summary>
    public string? LightBurnDistanceUnit { get; set; }

    // ---- where the laser is, as set on the Settings page. Null means "use the settings file". ----

    /// <summary>The print server's address. Overrides <see cref="LaserSettings.Host"/>.</summary>
    public string? Host { get; set; }

    /// <summary>The print server's LPR queue name. Overrides <see cref="LaserSettings.LprQueue"/>.</summary>
    public string? LprQueue { get; set; }

    /// <summary>"lpr" or "raw". Overrides <see cref="LaserSettings.SendMethod"/>.</summary>
    public string? SendMethod { get; set; }

    /// <summary>The bed's width, left to right, in inches. Overrides <see cref="LaserSettings.WorkspaceWidthMm"/>.</summary>
    public double? BedWidthInches { get; set; }

    /// <summary>The bed's depth, front to back, in inches. Overrides <see cref="LaserSettings.WorkspaceHeightMm"/>.</summary>
    public double? BedDepthInches { get; set; }

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LaserSend", "state.json");

    /// <summary>Reads the state. A missing or damaged file just means starting fresh.</summary>
    public static LocalState Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<LocalState>(File.ReadAllText(path)) ?? new LocalState()
                : new LocalState();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return new LocalState();
        }
    }

    /// <summary>
    /// Puts what was set on the Settings page over the values from the settings file.
    /// Anything not set there is left as the file has it.
    /// </summary>
    public void ApplyTo(LaserSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(Host)) settings.Host = Host.Trim();
        if (!string.IsNullOrWhiteSpace(LprQueue)) settings.LprQueue = LprQueue.Trim();
        if (!string.IsNullOrWhiteSpace(SendMethod)) settings.SendMethod = SendMethod.Trim();
        // Only a whole bed the laser can reach replaces the file's; a half-typed or damaged one is ignored.
        if (BedWidthInches is double width && BedDepthInches is double depth && BedSize.Mistake(width, depth) is null)
        {
            settings.WorkspaceWidthMm = width * BedSize.MillimetresPerInch;
            settings.WorkspaceHeightMm = depth * BedSize.MillimetresPerInch;
        }
    }

    /// <summary>Writes the state. Failing to save is not worth interrupting anyone for, so it returns false instead.</summary>
    public bool Save(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
