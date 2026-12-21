using System.Text.Json;
using System.Text.Json.Serialization;
using MercuryLaser.Sending;

namespace MercuryLaser.Experiments;

/// <summary>
/// Keeps what dad said about each experiment step: one JSON line in results.jsonl beside the
/// send log, and the same in plain words in the diary. Nothing is ever cut from it.
/// </summary>
/// <param name="folder">The send log's folder.</param>
/// <param name="activity">The diary.</param>
public sealed class ExperimentResultLog(string folder, ActivityLog activity)
{
    /// <summary>The file's name.</summary>
    public const string FileName = "results.jsonl";

    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Adds one result. False when it could not be written, so the person can be told: he typed it by hand.</summary>
    public bool Add(ExperimentResult result)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, FileName), JsonSerializer.Serialize(result, Options) + Environment.NewLine);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }

        activity.Write(result.Describe());
        return true;
    }
}
