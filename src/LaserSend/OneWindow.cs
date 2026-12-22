using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LaserSend;

/// <summary>
/// Lets one Laser Send be open at a time. A second one brings the first to the front and
/// ends: with two open, the same job is easily sent twice. Hold it for as long as the
/// program runs.
/// </summary>
internal sealed class OneWindow : IDisposable
{
    /// <summary>"Local": one for each person signed in to Windows.</summary>
    private const string MutexName = @"Local\LaserSend-one-window";

    /// <summary>How long to wait for a first copy that is still opening, or still closing.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(200);

    private const int ShowRestored = 9;     // SW_RESTORE

    private readonly Mutex _mutex;

    private OneWindow(Mutex mutex) => _mutex = mutex;

    /// <summary>
    /// Claims the right to open the window. Null when another Laser Send has it;
    /// <paramref name="broughtForward"/> then says whether its window was found and shown.
    /// </summary>
    public static OneWindow? TryClaim(out bool broughtForward)
    {
        broughtForward = false;
        Mutex mutex = new(initiallyOwned: false, MutexName);
        Stopwatch clock = Stopwatch.StartNew();
        do
        {
            // The wait is also the pause between looks. A copy that is closing lets go soon.
            if (Claimed(mutex)) return new OneWindow(mutex);
            broughtForward = BringOtherForward();
        }
        while (!broughtForward && clock.Elapsed < Patience);
        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }

    private static bool Claimed(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(BetweenLooks);
        }
        catch (AbandonedMutexException)
        {
            return true;        // the other copy ended without letting go (it crashed), so it is ours now
        }
    }

    /// <summary>Finds the window of another copy of this same program file and puts it in front.</summary>
    private static bool BringOtherForward()
    {
        bool found = false;
        foreach (Process process in Process.GetProcessesByName("LaserSend"))
        {
            using (process)
            {
                try
                {
                    if (found || process.Id == Environment.ProcessId) continue;
                    if (!string.Equals(process.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) continue;
                    nint window = process.MainWindowHandle;
                    if (window == 0) continue;      // still opening, a second extra copy like this one, or closing

                    if (IsIconic(window)) ShowWindow(window, ShowRestored);
                    // A question or the Experiments window may be open on top of it: that is the one to show.
                    SetForegroundWindow(GetLastActivePopup(window));
                    found = true;
                }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException)
                {
                    // It has just ended, or belongs to someone else.
                }
            }
        }
        return found;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    private static extern nint GetLastActivePopup(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint window);
}
