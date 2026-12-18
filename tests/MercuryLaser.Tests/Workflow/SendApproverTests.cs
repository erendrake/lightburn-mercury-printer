using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;
using MercuryLaser.Workflow;

namespace MercuryLaser.Tests.Workflow;

/// <summary>From the click on Send to the job going out. "The drawing" here is a few bytes that a test can change.</summary>
public sealed class SendApproverTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly SendLog _log;
    private readonly SendGate _gate = new() { JobReady = true };
    private readonly List<string> _questions = [];

    private byte[]? _drawing = [1, 2, 3];
    private string? _block;
    private Func<bool> _answer = () => true;

    public SendApproverTests() => _log = new SendLog(_folder.Path);

    public void Dispose() => _folder.Dispose();

    private SendApproval Approve(string? machineProblem = null, bool unsavedChanges = false)
    {
        SendApprover approver = new(_gate, Prepare, () => _block, Ask, _log);
        return approver.Approve(machineProblem, unsavedChanges, "sign.lbrn2");
    }

    private PreparedJob? Prepare() =>
        _drawing is byte[] bytes ? new PreparedJob(new LaserSettings(), new LaserJob([.. bytes], "report")) : null;

    private bool Ask(string question)
    {
        _questions.Add(question);
        return _answer();
    }

    [Fact]
    public void With_nothing_to_ask_the_job_goes_at_once()
    {
        SendApproval approval = Approve();

        Assert.Equal([1, 2, 3], approval.Job!.Job.Bytes);
        Assert.Empty(_questions);
    }

    [Fact]
    public void Several_concerns_make_one_question()
    {
        SendApproval approval = Approve(machineProblem: "The machine is the wrong size.", unsavedChanges: true);

        Assert.NotNull(approval.Job);
        string question = Assert.Single(_questions);
        Assert.Contains("1. The machine is the wrong size.", question);
        Assert.Contains("2. LightBurn has changes to sign.lbrn2", question);
    }

    [Fact]
    public void The_same_job_again_is_asked_about()
    {
        _log.Record("sign.lbrn2", [1, 2, 3], "report", "laser", sent: true, "Sent");

        Approve();

        Assert.Contains("already sent", Assert.Single(_questions));
    }

    [Fact]
    public void No_sends_nothing_and_adds_nothing()
    {
        _answer = () => false;

        Assert.Equal(SendApproval.No, Approve(unsavedChanges: true));
    }

    [Fact]
    public void A_drawing_saved_again_while_the_question_is_open_is_not_sent()
    {
        // Dad reads "not saved", saves in LightBurn, comes back and clicks Yes.
        _answer = () =>
        {
            _drawing = [4, 5, 6];
            return true;
        };

        SendApproval approval = Approve(unsavedChanges: true);

        Assert.Null(approval.Job);
        Assert.Equal(SendApprover.ChangedMeanwhile, approval.WhyNot);
    }

    [Fact]
    public void A_second_LightBurn_window_opened_while_the_question_is_open_stops_the_send()
    {
        _answer = () =>
        {
            _block = "2 LightBurn windows are open.";
            return true;
        };

        Assert.Null(Approve(unsavedChanges: true).Job);
    }

    [Fact]
    public void A_drawing_that_goes_bad_while_the_question_is_open_is_not_sent()
    {
        _answer = () =>
        {
            _drawing = null;
            return true;
        };

        Assert.Null(Approve(unsavedChanges: true).Job);
    }

    [Fact]
    public void Nothing_is_asked_when_sending_is_blocked_or_the_drawing_is_bad()
    {
        _block = "2 LightBurn windows are open.";
        Assert.Null(Approve(unsavedChanges: true).Job);

        _block = null;
        _drawing = null;
        Assert.Null(Approve(unsavedChanges: true).Job);

        Assert.Empty(_questions);
    }

    [Fact]
    public void Settings_that_cannot_reach_the_laser_stop_the_send()
    {
        _gate.NotReadyStatus = "Not ready to send.";

        Assert.Null(Approve().Job);
    }

    [Fact]
    public void The_drawing_is_held_still_while_the_question_is_open_and_let_go_after()
    {
        bool busy = false, canSend = true;
        _answer = () =>
        {
            (busy, canSend) = (_gate.Busy, _gate.CanSend);
            Assert.Equal(SendApproval.No, Approve());       // a second click meanwhile does nothing
            return false;
        };

        Approve(unsavedChanges: true);

        Assert.True(busy);
        Assert.False(canSend);
        Assert.False(_gate.Busy);
        Assert.True(_gate.CanSend);
    }

    [Fact]
    public void The_gate_opens_again_when_something_goes_wrong()
    {
        _answer = () => throw new InvalidOperationException("the window went away");

        Assert.Throws<InvalidOperationException>(() => Approve(unsavedChanges: true));
        Assert.False(_gate.Busy);
    }
}
