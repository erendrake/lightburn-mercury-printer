using MercuryLaser.Workflow;

namespace MercuryLaser.Tests.Workflow;

public class SendGateTests
{
    [Fact]
    public void Send_needs_a_job_and_nothing_in_the_way()
    {
        Assert.False(new SendGate().CanSend);
        Assert.True(new SendGate { JobReady = true }.CanSend);
        Assert.False(new SendGate { JobReady = true, NotReadyStatus = "No queue name." }.CanSend);
        Assert.False(new SendGate { JobReady = true, BlockReason = "Two windows." }.CanSend);
        Assert.False(new SendGate { JobReady = true, Sending = true }.CanSend);
        Assert.False(new SendGate { JobReady = true, Deciding = true }.CanSend);
    }

    [Fact]
    public void Busy_is_from_the_click_until_the_job_has_gone()
    {
        Assert.False(new SendGate { JobReady = true, BlockReason = "Two windows." }.Busy);
        Assert.True(new SendGate { Deciding = true }.Busy);
        Assert.True(new SendGate { Sending = true }.Busy);
    }
}
