using System.ComponentModel;
using System.Diagnostics;
using MercuryLaser.Release;
using MercuryLaser.Sending;
using Velopack;
using Velopack.Sources;

namespace LaserSend;

/// <summary>
/// Keeps an installed Laser Send up to date without asking anyone anything: looks for a
/// newer release when the window opens, and when someone clicks Check for updates on the
/// Settings page, downloads it quietly, and installs it after the window has closed. Never
/// while a job could be on its way to the laser.
///
/// Nothing here may get in the way of the work. Whatever goes wrong is a line in the
/// activity log, and this copy carries on as it is. The only class that knows Velopack.
/// </summary>
internal sealed class UpdateCheck(ActivityLog activity)
{
    /// <summary>The programs in the install folder. Installing an update closes any that are running.</summary>
    private static readonly string[] ProgramsInFolder = ["LaserSend", "mercury"];

    private UpdateManager? _manager;
    private VelopackAsset? _ready;
    private Task<UpdateResult>? _looking;

    /// <summary>
    /// Downloads a newer release if there is one. Never throws. Call it from the window's
    /// thread: asking while a look is still going on waits for that one, so the same file is
    /// never downloaded twice at once.
    /// </summary>
    public Task<UpdateResult> DownloadNewerAsync()
    {
        if (_looking is null || _looking.IsCompleted) _looking = LookAsync();
        return _looking;
    }

    private async Task<UpdateResult> LookAsync()
    {
        try
        {
            GithubSource source = new(ReleaseInfo.RepositoryUrl, accessToken: null, prerelease: false);
            UpdateManager manager = new(source);
            if (!manager.IsInstalled) return UpdateResult.NotInstalled;

            UpdateInfo? newer = await manager.CheckForUpdatesAsync();
            if (newer is null)
            {
                activity.Write("Looked for a newer Laser Send: this is the newest.");
                return UpdateResult.UpToDate;
            }

            await manager.DownloadUpdatesAsync(newer);
            _manager = manager;
            _ready = newer.TargetFullRelease;
            string version = _ready.Version.ToString();
            activity.Write($"Downloaded Laser Send {version}. It will be installed when the window closes.");
            return UpdateResult.Ready(version);
        }
        catch (Exception e)
        {
            // Any failure at all: no network, GitHub down, a full disk, a damaged download.
            activity.Write("Could not get a newer Laser Send.", $"{e.GetType().Name}: {e.Message}");
            // One downloaded by an earlier look is still there and still goes in on close.
            return _ready is null ? UpdateResult.Failed : UpdateResult.Ready(_ready.Version.ToString());
        }
    }

    /// <summary>
    /// Call when the window has closed. Hands a finished download to Velopack's updater,
    /// which waits for this program to end and then installs it. Does nothing without one.
    /// </summary>
    public void ApplyAfterExit()
    {
        if (_manager is null || _ready is null) return;
        try
        {
            if (AnotherCopyIsRunning())
            {
                // The updater would close the other copy, maybe in the middle of sending a job.
                activity.Write($"Laser Send {_ready.Version} not installed yet: another copy is open. It will be tried again next time.");
                return;
            }
            new InstallMarker(InstallMarker.DefaultPath).Write(_ready.Version.ToString());
            _manager.WaitExitThenApplyUpdates(_ready, silent: true, restart: false);
            activity.Write($"Installing Laser Send {_ready.Version}.");
        }
        catch (Exception e)
        {
            activity.Write($"Could not install Laser Send {_ready.Version}.", $"{e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>
    /// Whether an install started by closing the last window is still going on. A window
    /// opened now would be closed by it, so the program should step aside (InstallMarker).
    /// </summary>
    public static bool IsBeingInstalled() =>
        new InstallMarker(InstallMarker.DefaultPath).MustWait(AppVersion.Of(typeof(UpdateCheck).Assembly), UpdaterIsRunning());

    /// <summary>Looks for this install's own updater: Update.exe, one folder above the program.</summary>
    private static bool UpdaterIsRunning()
    {
        string updater = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Update.exe"));
        bool found = false;
        foreach (Process process in Process.GetProcessesByName("Update"))
        {
            using (process)
            {
                try
                {
                    found |= string.Equals(process.MainModule?.FileName, updater, StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException)
                {
                    // Someone else's program, or it has just ended. Not our updater.
                }
            }
        }
        return found;
    }

    private static bool AnotherCopyIsRunning()
    {
        foreach (string program in ProgramsInFolder)
        {
            Process[] running = Process.GetProcessesByName(program);
            bool another = running.Any(process => process.Id != Environment.ProcessId);
            foreach (Process process in running) process.Dispose();
            if (another) return true;
        }
        return false;
    }
}
