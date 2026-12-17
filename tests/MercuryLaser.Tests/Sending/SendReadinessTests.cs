using MercuryLaser.Configuration;
using MercuryLaser.Sending;

namespace MercuryLaser.Tests.Sending;

public class SendReadinessTests
{
    [Fact]
    public void Placeholder_queue_is_not_ready_with_the_settings_hint()
    {
        LaserSettings settings = new() { LprQueue = "PS-XXXXXX-P1" };

        string? status = SendReadiness.NotReadyStatus(settings);

        Assert.Equal("Not ready to send. The print server's queue name has not been set yet. Click Settings.", status);
    }

    [Fact]
    public void Configured_settings_are_ready()
    {
        Assert.Null(SendReadiness.NotReadyStatus(new LaserSettings { LprQueue = "PS-ABCDEF-P1" }));
    }
}
