using MercuryLaser.Sending;

namespace MercuryLaser.Tests.Sending;

public sealed class SendLogTests : IDisposable
{
    private static readonly byte[] JobA = [1, 2, 3, 4, 5];
    private static readonly byte[] JobB = [9, 9, 9];
    private const string Target = "192.168.1.43 (LPR queue PS-1A2B3C-P1)";

    private readonly string _folder = Directory.CreateTempSubdirectory("sendlog-").FullName;
    private DateTimeOffset _now = new(2026, 12, 4, 15, 41, 7, TimeSpan.FromHours(-7));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private SendLog Log() => new(Path.Combine(_folder, "sent"), () => _now);

    private void Later(TimeSpan time) => _now += time;

    [Fact]
    public void A_send_is_written_down_with_what_where_and_when()
    {
        SendRecord? record = Log().Record(@"C:\Users\dad\Documents\Sign.lbrn2", JobA, "the report", Target, sent: true, "Sent");

        Assert.NotNull(record);
        SendRecord read = Log().Read()[0];
        Assert.Equal(_now, read.When);
        Assert.Equal(@"C:\Users\dad\Documents\Sign.lbrn2", read.File);
        Assert.Equal(5, read.JobBytes);
        Assert.Equal(Target, read.Target);
        Assert.True(read.Sent);
        Assert.Equal("Sent", read.Outcome);
        Assert.Equal(SendLog.HashOf(JobA), read.JobHash);
    }

    [Fact]
    public void The_job_and_its_report_are_kept_beside_the_log_under_a_dated_name()
    {
        SendLog log = Log();

        SendRecord? record = log.Record(@"C:\Users\dad\Documents\Sign.lbrn2", JobA, "the report", Target, true, "Sent");

        Assert.Equal("2026-12-04_15-41-07_Sign.prn", record!.SavedJob);
        string jobs = Path.Combine(log.Folder, "jobs");
        Assert.Equal(JobA, File.ReadAllBytes(Path.Combine(jobs, "2026-12-04_15-41-07_Sign.prn")));
        Assert.Equal("the report", File.ReadAllText(Path.Combine(jobs, "2026-12-04_15-41-07_Sign.txt")));
    }

    [Theory]
    [InlineData(@"C:\x\Mom's sign (v2).lbrn2", "Mom-s-sign--v2")]
    [InlineData(@"C:\x\a:b*c?.lbrn2", "a-b-c")]
    [InlineData("", "job")]
    [InlineData(@"C:\x\....lbrn2", "job")]
    public void Names_that_cannot_be_file_names_are_cleaned_up(string file, string expected)
    {
        // Path.GetFileNameWithoutExtension behaves differently for some of these on Windows and
        // elsewhere, so only the cleaned part is checked.
        SendRecord? record = Log().Record(file, JobA, "", Target, true, "Sent");

        Assert.NotNull(record);
        Assert.EndsWith(".prn", record!.SavedJob);
        Assert.DoesNotContain(record.SavedJob!, c => c is ' ' or '\'' or '(' or ')' or '*' or '?' or ':');
        if (OperatingSystem.IsWindows() || !file.Contains('\\')) Assert.Contains(expected, record.SavedJob);
    }

    [Fact]
    public void A_failed_send_is_written_down_too()
    {
        Log().Record("Sign.lbrn2", JobA, "", Target, sent: false, "Could not reach 192.168.1.43 on port 515.");

        SendRecord read = Log().Read()[0];
        Assert.False(read.Sent);
        Assert.Equal("Could not reach 192.168.1.43 on port 515.", read.Outcome);
    }

    [Fact]
    public void Attempts_come_back_oldest_first()
    {
        SendLog log = Log();
        log.Record("One.lbrn2", JobA, "", Target, true, "Sent");
        Later(TimeSpan.FromMinutes(1));
        log.Record("Two.lbrn2", JobB, "", Target, true, "Sent");

        Assert.Equal("One.lbrn2 Two.lbrn2", string.Join(" ", log.Read().Select(r => r.File)));
    }

    [Fact]
    public void An_empty_or_missing_log_reads_as_nothing()
    {
        Assert.Empty(Log().Read());
        Assert.Null(Log().SentJustNow(JobA, TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public void A_damaged_line_does_not_spoil_the_rest()
    {
        SendLog log = Log();
        log.Record("One.lbrn2", JobA, "", Target, true, "Sent");
        File.AppendAllText(Path.Combine(log.Folder, "sends.jsonl"), "{ not json" + Environment.NewLine + Environment.NewLine);
        Later(TimeSpan.FromMinutes(1));
        log.Record("Two.lbrn2", JobB, "", Target, true, "Sent");

        Assert.Equal(2, log.Read().Count);
    }

    // ---- "was this just sent?" ----

    [Fact]
    public void The_same_job_sent_a_moment_ago_counts_as_just_sent()
    {
        SendLog log = Log();
        log.Record("Sign.lbrn2", JobA, "", Target, true, "Sent");
        Later(TimeSpan.FromMinutes(3));

        SendRecord? again = log.SentJustNow(JobA, TimeSpan.FromMinutes(10));

        Assert.NotNull(again);
        Assert.Equal("Sign.lbrn2", again!.File);
    }

    [Fact]
    public void After_the_window_has_passed_it_no_longer_counts()
    {
        SendLog log = Log();
        log.Record("Sign.lbrn2", JobA, "", Target, true, "Sent");
        Later(TimeSpan.FromMinutes(11));

        Assert.Null(log.SentJustNow(JobA, TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public void A_different_job_does_not_count()
    {
        SendLog log = Log();
        log.Record("Sign.lbrn2", JobA, "", Target, true, "Sent");

        Assert.Null(log.SentJustNow(JobB, TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public void A_failed_attempt_does_not_count_as_sent()
    {
        SendLog log = Log();
        log.Record("Sign.lbrn2", JobA, "", Target, sent: false, "Could not reach it.");

        Assert.Null(log.SentJustNow(JobA, TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public void Only_the_last_thing_sent_counts_so_going_back_to_an_earlier_drawing_is_not_a_repeat()
    {
        SendLog log = Log();
        log.Record("Sign.lbrn2", JobA, "", Target, true, "Sent");
        Later(TimeSpan.FromMinutes(1));
        log.Record("Other.lbrn2", JobB, "", Target, true, "Sent");
        Later(TimeSpan.FromMinutes(1));

        Assert.Null(log.SentJustNow(JobA, TimeSpan.FromMinutes(10)));
        Assert.NotNull(log.SentJustNow(JobB, TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public void A_failed_attempt_in_between_does_not_hide_the_send_before_it()
    {
        SendLog log = Log();
        log.Record("Sign.lbrn2", JobA, "", Target, true, "Sent");
        Later(TimeSpan.FromMinutes(1));
        log.Record("Sign.lbrn2", JobA, "", Target, sent: false, "Could not reach it.");

        Assert.NotNull(log.SentJustNow(JobA, TimeSpan.FromMinutes(10)));
    }

    // ---- keeping it from growing for ever ----

    [Fact]
    public void Only_the_newest_jobs_are_kept_as_files_each_with_its_report()
    {
        SendLog log = Log();
        for (int i = 0; i < SendLog.JobsKept + 5; i++)
        {
            log.Record($"Job{i}.lbrn2", [(byte)i], $"report {i}", Target, true, "Sent");
            Later(TimeSpan.FromSeconds(1));
        }

        string jobs = Path.Combine(log.Folder, "jobs");
        Assert.Equal(SendLog.JobsKept, Directory.GetFiles(jobs, "*.prn").Length);
        Assert.Equal(SendLog.JobsKept, Directory.GetFiles(jobs, "*.txt").Length);
        Assert.Empty(Directory.GetFiles(jobs, "*_Job0.prn"));                              // the oldest went
        Assert.Single(Directory.GetFiles(jobs, $"*_Job{SendLog.JobsKept + 4}.prn"));           // the newest stayed
        Assert.Equal(SendLog.JobsKept + 5, log.Read().Count);                              // the log keeps every line
    }

    [Fact]
    public void The_log_is_cut_back_to_its_newest_lines_when_it_gets_long()
    {
        SendLog log = Log();
        Directory.CreateDirectory(log.Folder);
        string line = System.Text.Json.JsonSerializer.Serialize(new SendRecord(_now, "Old.lbrn2", "h", 1, Target, true, "Sent"));
        File.WriteAllLines(Path.Combine(log.Folder, "sends.jsonl"), Enumerable.Repeat(line, SendLog.LinesKept * 2 - 1));

        log.Record("New.lbrn2", JobA, "", Target, true, "Sent");

        IReadOnlyList<SendRecord> records = log.Read();
        Assert.Equal(SendLog.LinesKept, records.Count);
        Assert.Equal("New.lbrn2", records[^1].File);
    }

    [Fact]
    public void A_log_that_cannot_be_written_gives_null_instead_of_throwing()
    {
        // A file where the folder should be.
        string blocker = Path.Combine(_folder, "blocker");
        File.WriteAllText(blocker, "x");
        SendLog log = new(Path.Combine(blocker, "sent"), () => _now);

        Assert.Null(log.Record("Sign.lbrn2", JobA, "", Target, true, "Sent"));
        Assert.Empty(log.Read());
    }

    [Fact]
    public void The_fingerprint_depends_only_on_the_bytes()
    {
        Assert.Equal(SendLog.HashOf([1, 2, 3]), SendLog.HashOf([1, 2, 3]));
        Assert.NotEqual(SendLog.HashOf([1, 2, 3]), SendLog.HashOf([1, 2, 4]));
        Assert.Equal(64, SendLog.HashOf([]).Length);
    }

    [Fact]
    public void The_default_place_is_the_persons_own_application_data_folder()
    {
        Assert.EndsWith(Path.Combine("LaserSend", "sent"), SendLog.DefaultFolder);
    }
}
