using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Xml;
using MercuryLaser.Calibration;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.LightBurn;
using MercuryLaser.LightBurn.Api;
using MercuryLaser.Machine;
using MercuryLaser.Release;
using MercuryLaser.Sending;
using MercuryLaser.Workflow;

namespace MercuryLaser.Cli;

/// <summary>
/// Command line for the Mercury laser.
///
///   mercury make                 write test-pattern.prn and print the legend
///   mercury make --send          the same, then send it to the laser
///   mercury convert FILE         turn a LightBurn project (.lbrn2) or an XPS printout (.oxps) into a job
///   mercury convert FILE --send
///   mercury convert FILE --page 2  send page 2 of a LightBurn file with several pages
///                                (without it, the page showing when the file was saved)
///   mercury send FILE.prn        send any existing job file as-is
///   mercury experiment list | <n> [<step>]   write the job files of an experiment (never sends)
///   mercury lightburn            show which file LightBurn has open and whether its machine is set up right
///                                (asks LightBurn for permission the first time)
///   mercury --version            print the version
///
/// Options:  --config pattern.json   -o output.prn
///           --front-to-back          engrave from the front of the table to the back (with the airflow)
///
/// Without --config, the laser's address, queue name and send method come from the
/// window's Settings page if they were set there on this computer.
///
/// The laser does not start on its own. After sending, press Start on its panel.
/// </summary>
public static class Program
{
    private const string Usage = """
        Usage:
          mercury make [--send] [--front-to-back] [--config pattern.json] [-o test-pattern.prn]
          mercury convert <file.lbrn2 | file.oxps> [--page N] [--send] [--front-to-back] [--config pattern.json] [-o job.prn]
          mercury send <file.prn> [--config pattern.json]
          mercury lightburn [--config pattern.json]
          mercury experiment list
          mercury experiment <n> [<step>] [--config pattern.json] [-o E<n>S<m>.prn]   (writes files only)
          mercury --version
        """;

    public static int Main(string[] args) => Run(args, AppPaths.Default);

    /// <summary>The whole command line. Tests pass their own folder for what the program keeps, so the real logs and settings stay out of it.</summary>
    public static int Run(string[] args, AppPaths paths)
    {
        try
        {
            return Execute(args, paths);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or IOException
                                      or SocketException or JsonException or AggregateException
                                      or NotSupportedException or InvalidDataException or XmlException
                                      or LightBurnApiException)
        {
            Console.Error.WriteLine($"Error: {(e as AggregateException)?.InnerException?.Message ?? e.Message}");
            return 1;
        }
    }

    private static int Execute(string[] args, AppPaths paths)
    {
        string command = args.Length > 0 ? args[0] : "";
        string? file = args.Length > 1 && !args[1].StartsWith('-') ? args[1] : null;
        string? outputPath = Option(args, "-o");
        bool send = args.Contains("--send");

        switch (command)
        {
            case "--version" or "version":
                Console.WriteLine($"mercury {AppVersion.Of(typeof(Program).Assembly)}");
                return 0;

            case "make":
            {
                LaserSettings settings = LoadSettings(args, paths);
                LaserJob job = TestPattern.Build(settings);
                outputPath ??= "test-pattern.prn";
                File.WriteAllBytes(outputPath, job.Bytes);
                File.WriteAllText(Path.ChangeExtension(outputPath, ".legend.txt"), job.Report);
                Console.WriteLine(job.Report);
                Console.WriteLine($"Wrote {outputPath} ({job.Bytes.Length:N0} bytes).");
                if (send) SendAndReport(settings, job.Bytes, job.Report, outputPath, paths);
                return 0;
            }
            case "convert" when file is not null:
            {
                LaserSettings settings = LoadSettings(args, paths);
                LaserJob job = DrawingConverter.ConvertFile(settings, file, page: PageOption(args));
                outputPath ??= Path.ChangeExtension(file, ".prn");
                File.WriteAllBytes(outputPath, job.Bytes);
                Console.WriteLine(job.Report);
                Console.WriteLine($"Wrote {outputPath} ({job.Bytes.Length:N0} bytes).");
                if (send) SendAndReport(settings, job.Bytes, job.Report, file, paths);
                return 0;
            }
            case "send" when file is not null:
            {
                LaserSettings settings = LoadSettings(args, paths);
                SendAndReport(settings, File.ReadAllBytes(file), $"Sent as it is with mercury send: {file}", file, paths);
                return 0;
            }
            case "experiment":
            {
                if (send)
                {
                    Console.WriteLine("Experiments are sent from the Experiments window, not from here.");
                    return 2;
                }

                List<string> words = Positionals(args);
                if (words.Count == 0 || words.Count > 2 || (words[0] == "list" && words.Count > 1))
                {
                    Console.WriteLine(Usage);
                    return 2;
                }

                ExperimentOverrides overrides = ExperimentOverrides.Load(null);
                if (words[0] == "list") return ExperimentCommand.List(overrides);
                return ExperimentCommand.Write(LoadSettings(args, paths), overrides, words[0], words.Count > 1 ? words[1] : null, outputPath);
            }
            case "lightburn":
                ShowWhatLightBurnHasOpen(LoadSettings(args, paths), paths);
                return 0;
            default:
                Console.WriteLine(Usage);
                return 2;
        }
    }

    /// <summary>
    /// Asks LightBurn's local API what is open and prints exactly what it says, then checks
    /// LightBurn's machine against the settings. Useful for checking that the API is
    /// reachable, and for seeing what LightBurn puts in "filename".
    /// </summary>
    private static void ShowWhatLightBurnHasOpen(LaserSettings settings, AppPaths paths)
    {
        LocalState state = LocalState.Load(paths.StateFile);
        using LightBurnApiClient api = new();

        int windows = LightBurnWindows.Count();
        Console.WriteLine($"LightBurn windows open: {windows}.");
        if (windows > 1)
        {
            Console.WriteLine("More than one is open. What follows comes from one of them, and it is not clear which. " +
                              "Laser Send refuses to follow or send until all but one are closed.");
        }

        if (state.LightBurnSecret is null)
        {
            Console.WriteLine("Asking LightBurn for permission. Click Allow in LightBurn within 30 seconds...");
            state.LightBurnSecret = api.Pair(ReleaseInfo.ProgramName);
            state.Save();
        }

        OpenProjectInfo project;
        try
        {
            project = api.GetOpenProject(state.LightBurnSecret);
        }
        catch (LightBurnApiException e) when (e.Problem == LightBurnApiProblem.NotAuthorized)
        {
            state.ForgetPermission();               // so the next run asks again
            throw;
        }

        Console.WriteLine($"LightBurn reports: filename \"{project.FileName}\", " +
                          $"{(project.Modified ? "unsaved changes" : "no unsaved changes")}, {project.ShapeCount} shape(s).");
        string? path = OpenFileLocator.Find(project.FileName, [state.LastFolder, .. OpenFileLocator.UsualFolders()]);
        Console.WriteLine(path is null ? "That file was not found on this computer." : $"Found at {path}");
        DisplayUnits? fromUnitsCall = api.GetUnits(state.LightBurnSecret);
        DisplayUnits? units = fromUnitsCall ?? project.Units;
        Console.WriteLine(DescribeMachine(project.Device, settings, units?.Distance));

        if (units is null)
        {
            Console.WriteLine("LightBurn did not say which units it uses. Speeds are shown in mm/s and sizes in mm.");
        }
        else
        {
            string source = fromUnitsCall is null
                ? " (from the project's labels: this pairing cannot ask for units; pair again to fix)"
                : "";
            Console.WriteLine($"LightBurn shows speeds in {units.Speed.Label} and sizes in {units.Distance.Label}{source}. " +
                              $"The laser's top speed is {units.Speed.Write(MercuryMachine.TopSpeedMmPerSecond)}.");
            state.RememberUnits(units.Speed.Label, units.Distance.Label);
        }

        // Everything LightBurn says, not just what we read, so the rest can be judged
        // before any of it is used (workpiece size and offset, machine_view, supports_z...).
        Console.WriteLine();
        Console.WriteLine("LightBurn's answers, exactly as sent (status, then body):");
        foreach (string apiPath in RawAnswerPaths)
            Console.WriteLine($"GET /{apiPath}: {api.GetRawAnswer(state.LightBurnSecret, apiPath)}");
    }

    /// <summary>
    /// The read-only calls `mercury lightburn` prints in full. All are within the
    /// permissions we pair with ("project" and "state"); an older pairing gets 401 on the
    /// "state" ones.
    /// </summary>
    private static readonly string[] RawAnswerPaths = ["api/project", "api/units", "api/status", "api/layers"];

    /// <summary>One or two lines on the machine LightBurn is set up for, and whether it matches the settings.</summary>
    /// <param name="shownIn">The unit to write the verdict's sizes in. Null means mm.</param>
    public static string DescribeMachine(LightBurnDeviceInfo? device, LaserSettings settings, DistanceUnit? shownIn = null)
    {
        DistanceUnit unit = shownIn ?? DistanceUnit.Millimetres;
        if (device is null) return "LightBurn did not say which machine it is set up for. Not checked.";

        string name = device.Name.Length > 0 ? $"\"{device.Name}\"" : "(no name)";
        if (device.Width is not double width || device.Height is not double height)
            return $"LightBurn's machine: {name}. It did not report a working size. Not checked.";

        // Printed exactly as LightBurn reports it, so a surprise in its answer can be seen.
        string units = device.DistanceUnits.Length > 0 ? $"\"{device.DistanceUnits}\"" : "not reported";
        string machine = $"LightBurn's machine: {name}, working size reported as {width:0.###} x {height:0.###}, distance units {units}.";
        string verdict = MachineSetupCheck.Problem(device, settings, unit) is string problem
            ? "NOT SET UP RIGHT. " + problem
            : $"That matches the settings ({unit.Size(settings.WorkspaceWidthMm, settings.WorkspaceHeightMm)}). " +
              "The origin corner is not checked here: each saved file says which corner it was drawn for, " +
              "and Laser Send follows the file.";
        return machine + Environment.NewLine + verdict;
    }

    /// <summary>Sends a job and says how it went. It goes in the same logs as a job sent from the window.</summary>
    private static void SendAndReport(LaserSettings settings, byte[] job, string report, string file, AppPaths paths)
    {
        SendRunner runner = new(new SendLog(paths.SentFolder), new ActivityLog(paths.ActivityFile), "mercury");
        Console.WriteLine($"Sending {job.Length:N0} bytes to {JobSender.Target(settings)}...");
        SendResult result = runner.Send(settings, job, report, Path.GetFileName(file), Path.GetFullPath(file),
                                        progress => Console.WriteLine(progress.Message));
        if (result.Failure is Exception failure) ExceptionDispatchInfo.Throw(failure);

        string onTry = result.Tries > 1 ? $" on try {result.Tries}" : "";
        Console.WriteLine($"Sent{onTry}. Press Start on the laser to run it.");
    }

    /// <summary>
    /// The settings file, with where the laser is taken from the window's Settings page if
    /// that has been filled in on this computer. Naming a file with --config uses that file alone.
    /// --front-to-back overrides the file's engrave order.
    /// </summary>
    private static LaserSettings LoadSettings(string[] args, AppPaths paths)
    {
        string? configPath = Option(args, "--config");
        LaserSettings settings = configPath is null
            ? LocalState.Load(paths.StateFile).SettingsInUse()
            : LaserSettings.Load(configPath);
        if (args.Contains("--front-to-back")) settings.EngraveOrder = EngraveOrder.FrontToBack;
        return settings;
    }

    /// <summary>The words after the command that are not options or option values, wherever they stand.</summary>
    private static List<string> Positionals(string[] args)
    {
        List<string> words = new();
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] is "--config" or "-o" or "--page") i++;
            else if (!args[i].StartsWith('-')) words.Add(args[i]);
        }

        return words;
    }

    /// <summary>The --page option as LightBurn numbers its pages (from 1), turned into a count from 0. Null when not given.</summary>
    private static int? PageOption(string[] args)
    {
        if (!args.Contains("--page")) return null;
        string text = Option(args, "--page") ?? "";
        if (!int.TryParse(text, out int page) || page < 1)
            throw new ArgumentException($"--page needs a page number, 1 for the first page. \"{text}\" is not one.");
        return page - 1;
    }

    /// <summary>The value that follows a named option, or null if the option is not there.</summary>
    private static string? Option(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
