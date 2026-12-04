using System.Windows.Forms;

namespace LaserSend;

/// <summary>Starts the Laser Send window. A file name on the command line is opened straight away.</summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Follow Windows: dark title bar and dark controls when Windows is dark, light when it is light.
        Application.SetColorMode(SystemColorMode.System);

        Application.Run(new MainForm(args.FirstOrDefault()));
    }
}
