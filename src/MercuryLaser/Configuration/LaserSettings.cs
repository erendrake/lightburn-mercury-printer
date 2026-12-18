using System.Text.Json;
using System.Text.Json.Serialization;
using MercuryLaser.Machine;

namespace MercuryLaser.Configuration;

/// <summary>
/// Everything in the settings file (pattern.json). Property names match the JSON keys,
/// ignoring case. Each group is used by a different part of the program.
/// </summary>
public sealed class LaserSettings
{
    public const string FileName = "pattern.json";

    // ---- where the laser is ----
    public string Host { get; set; } = "192.168.1.43";

    [JsonConverter(typeof(SendMethodConverter))]
    public SendMethod SendMethod { get; set; } = SendMethod.Lpr;

    /// <summary>In a queue name, the part that stands for "not filled in yet". The default has it, and so does print servers' help text.</summary>
    public const string UnsetQueueMark = "XXXXXX";

    public string LprQueue { get; set; } = $"PS-{UnsetQueueMark}-P1";
    public int LprPort { get; set; } = 515;
    public int RawPort { get; set; } = 9100;

    // ---- every job ----
    /// <summary>
    /// Job resolution for the test pattern, XPS printouts, and LightBurn files with nothing to
    /// engrave. A LightBurn file with Fill layers takes its resolution from their line interval.
    /// </summary>
    public int Dpi { get; set; } = 500;
    public bool ParkTopRight { get; set; } = true;

    /// <summary>
    /// Which way engraving works across the table: "backToFront" (the old driver's way) or
    /// "frontToBack" (with the airflow, so smoke drifts over wood not yet engraved).
    /// Front to back also does the engraved areas front first, whatever their layer.
    /// </summary>
    public EngraveOrder EngraveOrder { get; set; } = EngraveOrder.BackToFront;

    // ---- the test pattern ----
    public double OriginXmm { get; set; } = 30;
    public double OriginYmm { get; set; } = 20;
    public double CellMm { get; set; } = 20;
    public double GapMm { get; set; } = 5;
    public double MarginMm { get; set; } = 5;
    public GridSpec Fill { get; set; } = new() { Powers = [20, 40, 60], Speeds = [50, 100] };
    public GridSpec Outline { get; set; } = new() { Powers = [10, 20, 40], Speeds = [5, 15] };
    public CutoutSpec Cutout { get; set; } = new();

    // ---- XPS printouts ----
    // The order here is the order things are done: engraving first (in pen order),
    // then cuts (in pen order), so list the outer cut last. Inside each pen, cuts
    // inside an outline go before it; an outline cut before another pen's lines inside it is flagged.
    public List<PenSpec> Pens { get; set; } = PenSpec.Defaults();

    // By default the printed page's top-left corner is the table's home corner. Set both
    // of these to instead put the drawing's own top-left corner at a fixed spot.
    public double? MoveTopLeftToXmm { get; set; }
    public double? MoveTopLeftToYmm { get; set; }

    // ---- LightBurn files ----
    // The bed: the area work may go on, from the laser's home corner. LightBurn's device must
    // be the same size. The Settings page can set it per person, in inches (LocalState).
    // The corner LightBurn measures from is not a setting: each file says which corner it was saved for.
    public double WorkspaceWidthMm { get; set; } = MercuryMachine.TableXmm;
    public double WorkspaceHeightMm { get; set; } = MercuryMachine.TableYmm;

    /// <summary>A copy of these settings, to change without changing these. The copy shares the lists.</summary>
    public LaserSettings Copy() => (LaserSettings)MemberwiseClone();

    /// <summary>A copy of these settings with a different job resolution. The copy shares the lists.</summary>
    public LaserSettings WithDpi(int dpi)
    {
        LaserSettings copy = Copy();
        copy.Dpi = dpi;
        return copy;
    }

    /// <summary>
    /// Reads a settings file. With no path it looks for pattern.json in the current
    /// folder, then beside the program, and falls back to the built-in defaults.
    /// Comments and trailing commas are allowed in the file.
    /// </summary>
    public static LaserSettings Load(string? path)
    {
        if (path is null)
        {
            string beside = Path.Combine(AppContext.BaseDirectory, FileName);
            if (File.Exists(FileName)) path = FileName;
            else if (File.Exists(beside)) path = beside;
            else return new LaserSettings();
        }
        return Parse(File.ReadAllText(path), path);
    }

    /// <summary>Reads settings from JSON text. <paramref name="source"/> is only used in error messages.</summary>
    public static LaserSettings Parse(string json, string source = "settings")
    {
        JsonSerializerOptions options = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };
        return JsonSerializer.Deserialize<LaserSettings>(json, options)
               ?? throw new InvalidOperationException($"{source} is empty.");
    }
}
