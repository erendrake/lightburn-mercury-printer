using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace MercuryLaser.Sending;

/// <summary>
/// A record of everything sent to the laser from this computer, so that later someone
/// can see exactly what went out and when. Kept in the person's own application-data
/// folder:
///
///   sends.jsonl      one line per attempt (a <see cref="SendRecord"/> as JSON)
///   jobs\            the last few jobs themselves (.prn) with the report shown for each (.txt)
///
/// Writing the log must never get in the way of the work, so nothing here throws: a log
/// that cannot be written is simply not written.
/// </summary>
/// <param name="folder">Where the log lives. Tests pass a temporary folder.</param>
/// <param name="clock">The time now. Tests pass a fixed one.</param>
public sealed class SendLog(string folder, Func<DateTimeOffset>? clock = null)
{
    /// <summary>How many jobs are kept as files. Older ones are removed.</summary>
    public const int JobsKept = 20;

    /// <summary>The log is cut back to this many lines when it grows to twice that.</summary>
    public const int LinesKept = 1000;

    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LaserSend", "sent");

    public string Folder { get; } = folder;

    private string LogPath => Path.Combine(Folder, "sends.jsonl");
    private string JobsFolder => Path.Combine(Folder, "jobs");

    /// <summary>A fingerprint of a job: the same bytes always give the same one.</summary>
    public static string HashOf(byte[] job) => Convert.ToHexString(SHA256.HashData(job)).ToLowerInvariant();

    /// <summary>
    /// Writes down one attempt and keeps a copy of the job and its report.
    /// Returns the record, or null if nothing could be written.
    /// </summary>
    public SendRecord? Record(string file, byte[] job, string report, string target, bool sent, string outcome,
                              int tries = 1, double seconds = 0, string? detail = null)
    {
        DateTimeOffset now = _clock();
        try
        {
            Directory.CreateDirectory(JobsFolder);
            string stamp = now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            string savedJob = $"{stamp}_{SafeName(file)}.prn";
            File.WriteAllBytes(Path.Combine(JobsFolder, savedJob), job);
            File.WriteAllText(Path.Combine(JobsFolder, Path.ChangeExtension(savedJob, ".txt")), report);

            SendRecord record = new(now, file, HashOf(job), job.Length, target, sent, outcome, savedJob,
                                    tries, Math.Round(seconds, 1), detail);
            File.AppendAllText(LogPath, JsonSerializer.Serialize(record) + Environment.NewLine);
            Tidy();
            return record;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Every attempt on record, oldest first. Lines that cannot be read are skipped.</summary>
    public IReadOnlyList<SendRecord> Read()
    {
        List<SendRecord> records = [];
        try
        {
            if (!File.Exists(LogPath)) return records;
            foreach (string line in File.ReadLines(LogPath))
            {
                if (line.Trim().Length == 0) continue;
                try
                {
                    if (JsonSerializer.Deserialize<SendRecord>(line) is SendRecord record) records.Add(record);
                }
                catch (JsonException)
                {
                    // A damaged line (a crash mid-write, an edit by hand) does not spoil the rest.
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // An unreadable log is the same as no log.
        }
        return records;
    }

    /// <summary>
    /// The latest successful send of exactly this job within <paramref name="window"/>, or null.
    /// Only the very last successful send counts: if something else was sent in between, the
    /// laser has moved on and sending this one again is not a repeat by mistake.
    /// </summary>
    public SendRecord? SentJustNow(byte[] job, TimeSpan window)
    {
        SendRecord? last = LastSuccessful(job);
        if (last is null) return null;
        TimeSpan age = _clock() - last.When;
        return age >= TimeSpan.Zero && age <= window ? last : null;
    }

    /// <summary>
    /// The latest successful send, if it was exactly this job, however long ago. Null when the
    /// last successful send was a different job, or nothing has been sent.
    /// </summary>
    public SendRecord? LastSuccessful(byte[] job)
    {
        SendRecord? last = Read().LastOrDefault(record => record.Sent);
        return last is not null && last.JobHash == HashOf(job) ? last : null;
    }

    /// <summary>Removes the oldest kept jobs and the oldest log lines once there are too many.</summary>
    private void Tidy()
    {
        // The names start with the date and time, so sorting by name is sorting by age.
        List<string> jobs = Directory.GetFiles(JobsFolder, "*.prn").Order(StringComparer.Ordinal).ToList();
        foreach (string old in jobs.Take(Math.Max(0, jobs.Count - JobsKept)))
        {
            File.Delete(old);
            File.Delete(Path.ChangeExtension(old, ".txt"));
        }

        string[] lines = File.ReadAllLines(LogPath);
        if (lines.Length >= LinesKept * 2) File.WriteAllLines(LogPath, lines[^LinesKept..]);
    }

    /// <summary>The drawing's name with anything that cannot be in a file name taken out.</summary>
    private static string SafeName(string file)
    {
        // Split on both kinds of slash and drop the extension by hand, so every name is handled the
        // same everywhere. Path.GetFileNameWithoutExtension would read "a:b" as drive "a:" on Windows.
        string name = file[(file.LastIndexOfAny(['/', '\\']) + 1)..];
        int dot = name.LastIndexOf('.');
        if (dot > 0) name = name[..dot];
        char[] cleaned = name.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray();
        string safe = new string(cleaned).Trim('-');
        if (safe.Length > 40) safe = safe[..40];
        return safe.Length > 0 ? safe : "job";
    }
}
