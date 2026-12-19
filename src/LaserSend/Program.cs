using System.Windows.Forms;
using Velopack;

namespace LaserSend;

/// <summary>Starts the Laser Send window. A file name on the command line is opened straight away.</summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Must come first: the installer runs this program for a moment to set itself up.
        // Updates are installed when the window closes (UpdateCheck), never at start, when
        // another copy could be in the middle of sending a job.
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();

        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Follow Windows: dark title bar and dark controls when Windows is dark, light when it is light.
        Application.SetColorMode(SystemColorMode.System);

        if (UpdateCheck.IsBeingInstalled())
        {
            // The updater closes every Laser Send it finds. Better to say so than to vanish.
            MessageBox.Show("Laser Send is installing a newer version of itself. Open it again in a minute.",
                MainForm.ApplicationName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.Run(new MainForm(args.FirstOrDefault()));
    }
}
