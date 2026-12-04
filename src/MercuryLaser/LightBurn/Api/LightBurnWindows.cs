using System.ComponentModel;
using System.Diagnostics;

namespace MercuryLaser.LightBurn.Api;

/// <summary>
/// Counts the LightBurn windows that are open.
///
/// Each LightBurn window is a running copy of the program of its own (File, New Window
/// starts another one) and holds one drawing. Only one of them can answer on LightBurn's
/// API address, and nothing says which. So with two open, "the file LightBurn has open"
/// has no single answer, and following has to stop until one is closed.
/// </summary>
public static class LightBurnWindows
{
    /// <summary>The name LightBurn runs under (LightBurn.exe on Windows).</summary>
    public const string ProcessName = "LightBurn";

    /// <returns>How many copies of LightBurn are running. 0 if that cannot be found out.</returns>
    public static int Count()
    {
        try
        {
            Process[] running = Process.GetProcessesByName(ProcessName);
            foreach (Process process in running) process.Dispose();
            return running.Length;
        }
        catch (Exception e) when (e is InvalidOperationException or PlatformNotSupportedException or Win32Exception)
        {
            return 0;
        }
    }
}
