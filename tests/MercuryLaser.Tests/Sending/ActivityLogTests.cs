using MercuryLaser.Sending;

namespace MercuryLaser.Tests.Sending;

public class ActivityLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "LaserSendTests", Guid.NewGuid().ToString("N"));
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.FromHours(-7));

    private string LogPath => Path.Combine(_folder, "sent", "activity.log");

    private ActivityLog Log() => new(LogPath, () => Noon);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Each_event_is_one_line_with_the_time()
    {
        ActivityLog log = Log();

        log.Write("Sending Sign.lbrn2, 26,043 bytes, to 192.168.1.28 (LPR queue PS-7270EE-P1).");
        log.Write("Sent, in 2.1 seconds.");

        Assert.Equal(
            [
                "2026-12-08 12:00:00 -07:00  Sending Sign.lbrn2, 26,043 bytes, to 192.168.1.28 (LPR queue PS-7270EE-P1).",
                "2026-12-08 12:00:00 -07:00  Sent, in 2.1 seconds.",
            ],
            File.ReadAllLines(LogPath));
    }

    [Fact]
    public void The_technical_detail_follows_the_plain_message_on_the_same_line()
    {
        Log().Write("Not sent: Could not reach 192.168.1.28 on port 515.", "TimedOut: A connection attempt failed");

        Assert.Equal(
            "2026-12-08 12:00:00 -07:00  Not sent: Could not reach 192.168.1.28 on port 515.  | TimedOut: A connection attempt failed",
            File.ReadAllLines(LogPath).Single());
    }

    [Fact]
    public void Text_with_line_breaks_still_takes_one_line()
    {
        Log().Write("first\r\nsecond", "third\nfourth");

        Assert.Equal("2026-12-08 12:00:00 -07:00  first second  | third fourth", File.ReadAllLines(LogPath).Single());
    }

    [Fact]
    public void The_folder_is_made_if_it_is_not_there()
    {
        Assert.False(Directory.Exists(_folder));

        Log().Write("Laser Send started.");

        Assert.True(File.Exists(LogPath));
    }

    [Fact]
    public void A_log_that_has_grown_large_loses_its_older_half_and_keeps_the_newest()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
        string filler = new('x', 1000);
        File.WriteAllLines(LogPath, Enumerable.Range(1, 600).Select(i => $"old line {i} {filler}"));
        Assert.True(new FileInfo(LogPath).Length > ActivityLog.LargestBytes);

        Log().Write("the newest line");

        string[] lines = File.ReadAllLines(LogPath);
        Assert.Equal(301, lines.Length);
        Assert.StartsWith("old line 301 ", lines[0]);
        Assert.EndsWith("the newest line", lines[^1]);
    }

    [Fact]
    public void A_log_that_cannot_be_written_never_stops_the_work()
    {
        // A folder where the file should be: every write fails.
        Directory.CreateDirectory(LogPath);

        Log().Write("this goes nowhere");

        Assert.True(Directory.Exists(LogPath));
    }

    [Fact]
    public void The_default_place_is_beside_the_send_log()
    {
        Assert.Equal(Path.Combine(SendLog.DefaultFolder, "activity.log"), ActivityLog.DefaultPath);
    }
}
