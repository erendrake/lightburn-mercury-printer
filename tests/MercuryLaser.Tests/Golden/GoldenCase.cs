using System.Runtime.CompilerServices;
using MercuryLaser.Configuration;

namespace MercuryLaser.Tests.Golden;

/// <summary>
/// One folder under Golden/Cases: a drawing, optional settings, and what it must turn into.
/// The tests read and write these folders in the source tree, not in the build output, so
/// regenerating the expected files changes the files that get committed.
/// </summary>
/// <param name="Name">The folder name, which is also the test case's name.</param>
/// <param name="Folder">The folder's full path in the source tree.</param>
internal sealed record GoldenCase(string Name, string Folder)
{
    /// <summary>Set this environment variable to 1 to rewrite every case's expected files from the current code.</summary>
    public const string UpdateVariable = "MERCURY_UPDATE_GOLDEN";

    /// <summary>Optional. Settings for this case, read like pattern.json. Without it the built-in defaults are used.</summary>
    public const string SettingsFile = "settings.json";

    public const string ExpectedJob = "expected.prn";
    public const string ExpectedSummary = "expected.txt";
    public const string ActualJob = "actual.prn";
    public const string ActualSummary = "actual.txt";

    private static readonly string[] DrawingExtensions = [".lbrn2", ".lbrn", ".xps", ".oxps"];

    /// <summary>Where the case folders live in the source tree.</summary>
    public static string CasesFolder { get; } = Path.Combine(SourceFolder(), "Cases");

    /// <summary>True when the expected files should be rewritten instead of checked.</summary>
    public static bool Updating => Environment.GetEnvironmentVariable(UpdateVariable) == "1";

    /// <summary>Every case folder, by name. Hidden folders (a leading dot), which tools leave behind, are not cases.</summary>
    public static IEnumerable<string> AllNames() =>
        Directory.EnumerateDirectories(CasesFolder)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(name => !name.StartsWith('.'))
            .Order(StringComparer.Ordinal);

    public static GoldenCase Named(string name) => new(name, Path.Combine(CasesFolder, name));

    /// <summary>The one drawing in the folder. Its file name becomes the job name, so it is part of the expected bytes.</summary>
    public string DrawingPath
    {
        get
        {
            List<string> drawings = Directory.EnumerateFiles(Folder)
                .Where(path => DrawingExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
                .ToList();
            if (drawings.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Golden case {Name} must hold exactly one drawing ({string.Join(", ", DrawingExtensions)}); found {drawings.Count}.");
            }
            return drawings[0];
        }
    }

    public LaserSettings Settings
    {
        get
        {
            string path = PathTo(SettingsFile);
            return File.Exists(path) ? LaserSettings.Load(path) : new LaserSettings();
        }
    }

    public bool HasOwnSettings => File.Exists(PathTo(SettingsFile));

    public string PathTo(string fileName) => Path.Combine(Folder, fileName);

    /// <summary>The folder this source file is in, as the compiler saw it.</summary>
    private static string SourceFolder([CallerFilePath] string thisFile = "") =>
        Path.GetDirectoryName(thisFile) ?? throw new InvalidOperationException("Cannot tell where the golden cases are.");
}
