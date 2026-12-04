using MercuryLaser.Sending;

namespace MercuryLaser.Tests.Sending;

public class SendConcernsTests
{
    private static readonly SendRecord Earlier = new(
        new DateTimeOffset(2026, 12, 4, 15, 41, 0, TimeSpan.FromHours(-7)), "sign.lbrn2", "abc", 100, "192.168.1.43", true, "Sent");

    [Fact]
    public void Nothing_to_worry_about_gives_no_concerns()
    {
        Assert.Empty(SendConcerns.For(machineProblem: null, unsavedChanges: false, "sign.lbrn2", sentJustNow: null));
    }

    [Fact]
    public void Unsaved_changes_are_a_concern_and_say_what_the_laser_would_get()
    {
        IReadOnlyList<string> concerns = SendConcerns.For(null, unsavedChanges: true, "sign.lbrn2", null);

        Assert.Equal("LightBurn has changes to sign.lbrn2 that have not been saved. " +
                     "The laser would get the drawing as it was last saved.", string.Join("|", concerns));
    }

    [Fact]
    public void A_job_that_was_just_sent_is_a_concern_and_says_when()
    {
        IReadOnlyList<string> concerns = SendConcerns.For(null, false, "sign.lbrn2", Earlier);

        Assert.Equal(1, concerns.Count);
        Assert.StartsWith($"This same job was already sent at {Earlier.When:t}, and the drawing has not changed since.", concerns[0]);
    }

    [Fact]
    public void A_machine_problem_is_passed_on_as_it_is()
    {
        Assert.Equal("The machine is wrong.", string.Join("|", SendConcerns.For("The machine is wrong.", false, "sign.lbrn2", null)));
    }

    [Fact]
    public void All_three_come_in_a_fixed_order_machine_first()
    {
        IReadOnlyList<string> concerns = SendConcerns.For("The machine is wrong.", true, "sign.lbrn2", Earlier);

        Assert.Equal(3, concerns.Count);
        Assert.Equal("The machine is wrong.", concerns[0]);
        Assert.StartsWith("LightBurn has changes", concerns[1]);
        Assert.StartsWith("This same job was already sent", concerns[2]);
    }

    [Fact]
    public void One_concern_makes_a_plain_question()
    {
        string question = SendConcerns.Question(["The machine is wrong."]);

        Assert.Equal("The machine is wrong." + Environment.NewLine + Environment.NewLine + "Send to the laser anyway?", question);
    }

    [Fact]
    public void Several_concerns_are_numbered_in_one_question()
    {
        string question = SendConcerns.Question(["First thing.", "Second thing."]);

        Assert.Contains("1. First thing.", question);
        Assert.Contains("2. Second thing.", question);
        Assert.EndsWith("Send to the laser anyway?", question);
        Assert.Equal(1, question.Split("Send to the laser anyway?").Length - 1);
    }

    [Fact]
    public void Just_sent_means_within_ten_minutes()
    {
        Assert.Equal(TimeSpan.FromMinutes(10), SendConcerns.JustSentWindow);
    }
}
