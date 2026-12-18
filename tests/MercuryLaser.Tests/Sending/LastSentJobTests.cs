using MercuryLaser.Sending;

namespace MercuryLaser.Tests.Sending;

public class LastSentJobTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 17, 15, 41, 0, TimeSpan.FromHours(-7));

    [Fact]
    public void Nothing_sent_yet_means_no_repeat()
    {
        Assert.Null(new LastSentJob().SentBefore([1, 2, 3]));
    }

    [Fact]
    public void The_same_bytes_again_is_a_repeat_and_says_when()
    {
        LastSentJob last = new();
        last.Remember([1, 2, 3], At);

        Assert.Equal(At, last.SentBefore([1, 2, 3]));
    }

    [Fact]
    public void Different_bytes_are_not_a_repeat_and_only_the_last_job_counts()
    {
        LastSentJob last = new();
        last.Remember([1, 2, 3], At);
        last.Remember([4, 5], At.AddMinutes(1));

        Assert.Null(last.SentBefore([1, 2, 3]));
        Assert.Null(last.SentBefore([4, 5, 6]));
        Assert.Equal(At.AddMinutes(1), last.SentBefore([4, 5]));
    }

    [Fact]
    public void Changing_the_array_after_remembering_does_not_change_what_was_sent()
    {
        LastSentJob last = new();
        byte[] job = [1, 2, 3];
        last.Remember(job, At);
        job[0] = 9;

        Assert.Null(last.SentBefore(job));
    }

    [Fact]
    public void The_repeat_question_uses_the_main_window_wording()
    {
        string question = SendConcerns.Question([SendConcerns.SentAgain(At)]);

        Assert.StartsWith($"This same job was already sent at {At:t}, and the drawing has not changed since.", question);
        Assert.EndsWith("Send to the laser anyway?", question);
    }
}
