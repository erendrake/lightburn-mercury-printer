using System.Globalization;
using MercuryLaser.Configuration;

namespace MercuryLaser.Release;

/// <summary>
/// A small file that says "a newer Laser Send is being installed right now". Closing the
/// window starts the updater, which closes every Laser Send it finds and then swaps the
/// program. A window opened in those few seconds would vanish, maybe in the middle of
/// sending a job, so a new window looks here first.
///
/// It must never lock anyone out: whenever in doubt, the answer is to open as usual.
/// </summary>
/// <param name="path">The file. Tests pass a temporary one.</param>
/// <param name="clock">The time now. Tests pass a fixed one.</param>
public sealed class InstallMarker(string path, Func<DateTimeOffset>? clock = null)
{
    /// <summary>An install that takes longer than this is stuck, and no reason to wait.</summary>
    public static readonly TimeSpan LongestInstall = TimeSpan.FromMinutes(3);

    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);

    public static string DefaultPath => Path.Combine(Path.GetDirectoryName(LocalState.DefaultPath)!, "installing.txt");

    /// <summary>Call just before starting the updater.</summary>
    public void Write(string version)
    {
        try
        {
            if (Path.GetDirectoryName(path) is string folder && folder.Length > 0) Directory.CreateDirectory(folder);
            File.WriteAllText(path, $"{version}\n{_clock().ToString("O", CultureInfo.InvariantCulture)}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Without the marker the install still works; only the warning is lost.
        }
    }

    /// <summary>
    /// Whether a window that is just opening should step aside. Once the install is over,
    /// however it ended, this also removes the marker.
    /// </summary>
    /// <param name="runningVersion">The version that is opening (<see cref="AppVersion"/>).</param>
    /// <param name="updaterIsRunning">Whether the updater program is running now.</param>
    public bool MustWait(string runningVersion, bool updaterIsRunning)
    {
        try
        {
            if (!File.Exists(path)) return false;
            string[] lines = File.ReadAllLines(path);
            bool installing = updaterIsRunning
                && lines.Length == 2
                && lines[0] != runningVersion
                && DateTimeOffset.TryParse(lines[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset started)
                && _clock() - started <= LongestInstall;
            if (!installing) File.Delete(path);
            return installing;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
