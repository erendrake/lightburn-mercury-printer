using MercuryLaser.Sending;

namespace MercuryLaser.Tests.Sending;

public class SentStatusTests
{
    private static readonly DateTime At = new(2026, 12, 17, 15, 41, 0);

    [Fact]
    public void An_ordinary_send_says_to_press_Start()
    {
        Assert.Equal($"Sent at {At:t}. Press Start on the laser.", SentStatus.Text(At, 1));
        Assert.Equal($"Sent at {At:t} on try 2. Press Start on the laser.", SentStatus.Text(At, 2, startAfterSending: true));
    }

    [Fact]
    public void A_send_only_step_says_not_to_press_Start()
    {
        string text = SentStatus.Text(At, 1, startAfterSending: false);
        Assert.Equal($"Sent at {At:t}. Do not press Start this time.", text);
        Assert.DoesNotContain("Press Start on the laser", text);
    }
}
