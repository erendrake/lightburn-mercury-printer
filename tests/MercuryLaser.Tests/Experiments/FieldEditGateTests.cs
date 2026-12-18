using MercuryLaser.Experiments;

namespace MercuryLaser.Tests.Experiments;

/// <summary>The stamp boxes: a job built for old text is never sent, and a rebuild never lands mid-send.</summary>
public class FieldEditGateTests
{
    [Fact]
    public void A_ready_job_may_be_sent_until_a_field_changes()
    {
        FieldEditGate gate = new();
        Assert.True(gate.MaySend(jobReady: true));
        Assert.False(gate.MaySend(jobReady: false));

        gate.Edited();                                              // typed a letter: the job is for the old text
        Assert.False(gate.MaySend(jobReady: true));

        Assert.True(gate.RebuildDue(sending: false));
        gate.Rebuilt();
        Assert.True(gate.MaySend(jobReady: true));
    }

    [Fact]
    public void A_rebuild_due_while_sending_waits_for_the_send_to_finish()
    {
        FieldEditGate gate = new();
        Assert.False(gate.SendFinished());                          // nothing owed

        gate.Edited();
        Assert.False(gate.RebuildDue(sending: true));               // not now: the job is going out
        Assert.False(gate.MaySend(jobReady: true));
        Assert.True(gate.SendFinished());                           // build it once the send is over

        gate.Rebuilt();
        Assert.False(gate.SendFinished());
        Assert.True(gate.MaySend(jobReady: true));
    }
}
