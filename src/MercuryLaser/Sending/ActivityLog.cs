using System.Globalization;
using MercuryLaser.Configuration;

namespace MercuryLaser.Sending;

/// <summary>
/// A plain text diary of what the program did, one line per event with the time: every
/// send, every try within it, every connection check, and the technical cause of each
/// failure. The window shows a person plain words; this keeps the rest, so that someone
/// helping later can see what really happened.
///
/// It lives beside the send log (<see cref="SendLog"/>). Like that log, it must never get
/// in the way of the work: a line that cannot be written is simply not written.
/// </summary>
/// <param name="path">The file to write. Tests pass a temporary one.</param>
/// <param name="clock">The time now. Tests pass a fixed one.</param>
public sealed class ActivityLog(string path, Func<DateTimeOffset>? clock = null)
{
    /// <summary>When the file grows past this, the older half is dropped.</summary>
    public const int LargestBytes = 512 * 1024;

    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);
    private readonly object _gate = new();

    public static string DefaultPath => AppPaths.Default.ActivityFile;

    public string Path { get; } = path;

    /// <summary>Adds one line: the time, what happened, and the technical detail if there is any.</summary>
    public void Write(string message, string detail = "")
    {
        string when = _clock().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
        string line = detail.Length > 0 ? $"{when}  {OneLine(message)}  | {OneLine(detail)}" : $"{when}  {OneLine(message)}";
        lock (_gate)
        {
            try
            {
                if (System.IO.Path.GetDirectoryName(Path) is string folder && folder.Length > 0) Directory.CreateDirectory(folder);
                DropOlderHalfIfLarge();
                File.AppendAllText(Path, line + Environment.NewLine);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // The diary is a help, not a requirement.
            }
        }
    }

    private void DropOlderHalfIfLarge()
    {
        FileInfo file = new(Path);
        if (!file.Exists || file.Length <= LargestBytes) return;
        string[] lines = File.ReadAllLines(Path);
        File.WriteAllLines(Path, lines.Skip(lines.Length / 2));
    }

    /// <summary>Keeps one event on one line, whatever the text contains.</summary>
    private static string OneLine(string text) => text.ReplaceLineEndings(" ").Trim();
}
