using MercuryLaser.Sim.Printing;

namespace LaserSim;

/// <summary>The command line: <c>LaserSim [--port N] [--queue NAME] [job.prn ...]</c>.</summary>
internal sealed record StartOptions(string Queue, int Port, IReadOnlyList<string> JobFiles)
{
    /// <exception cref="ArgumentException">Something on the command line makes no sense. The message says what.</exception>
    public static StartOptions Parse(string[] args)
    {
        string queue = VirtualPrintServer.DefaultQueue;
        int port = VirtualPrintServer.DefaultPort;
        List<string> files = [];
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is not ("--port" or "--queue"))
            {
                files.Add(args[i]);
                continue;
            }
            string option = args[i];
            if (++i == args.Length) throw new ArgumentException($"{option} needs a value after it.");
            if (option == "--queue") queue = args[i];
            else if (!int.TryParse(args[i], out port) || port is < 1 or > 65535) throw new ArgumentException($"\"{args[i]}\" is not a port number.");
        }
        return new StartOptions(queue, port, files);
    }
}
