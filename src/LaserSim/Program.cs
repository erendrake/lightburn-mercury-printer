using System.Windows.Forms;

namespace LaserSim;

/// <summary>Starts the simulator. See <see cref="StartOptions"/> for the command line.</summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetColorMode(SystemColorMode.System);

        StartOptions options;
        try
        {
            options = StartOptions.Parse(args);
        }
        catch (ArgumentException e)
        {
            MessageBox.Show(e.Message, SimForm.ApplicationName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Application.Run(new SimForm(options));
    }
}
