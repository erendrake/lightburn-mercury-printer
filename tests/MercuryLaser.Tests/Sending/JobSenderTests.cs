using MercuryLaser.Configuration;
using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Sending;

public class JobSenderTests
{
    private static readonly byte[] Job = [1, 2, 3, 4, 5];

    [Fact]
    public void Lpr_is_the_default_and_uses_the_queue_and_port_from_the_settings()
    {
        using FakePrintServer server = FakePrintServer.Lpd();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = server.Port, LprQueue = "PS-ABCDEF-P1" };

        JobSender.Send(settings, Job);
        server.WaitUntilDone();

        Assert.Equal("PS-ABCDEF-P1", server.Queue);
        Assert.Equal(Job, server.Data);
    }

    [Fact]
    public void Raw_uses_the_raw_port_from_the_settings()
    {
        using FakePrintServer server = FakePrintServer.Raw();
        LaserSettings settings = new() { Host = "127.0.0.1", SendMethod = "RAW", RawPort = server.Port };

        JobSender.Send(settings, Job);
        server.WaitUntilDone();

        Assert.Equal(Job, server.Data);
    }

    [Fact]
    public void Sending_is_refused_until_the_placeholder_queue_name_is_replaced()
    {
        // The defaults still have PS-XXXXXX-P1. Nothing is sent anywhere.
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => JobSender.Send(new LaserSettings(), Job));

        Assert.Contains("queue name has not been set yet", error.Message);
        Assert.Contains("Settings in Laser Send", error.Message);
        Assert.Contains("lprQueue in pattern.json", error.Message);
    }

    [Fact]
    public void An_unknown_send_method_is_refused()
    {
        LaserSettings settings = new() { SendMethod = "carrier pigeon" };

        Assert.Throws<InvalidOperationException>(() => JobSender.Send(settings, Job));
    }

    [Fact]
    public void Describe_says_where_a_job_would_go()
    {
        Assert.Equal("LPR queue PS-ABCDEF-P1", JobSender.Describe(new LaserSettings { LprQueue = "PS-ABCDEF-P1" }));
        Assert.Equal("raw port 9100", JobSender.Describe(new LaserSettings { SendMethod = "raw" }));
    }

    // ---- ready or not, from the settings alone ----

    [Fact]
    public void Settings_with_an_address_and_a_real_queue_name_are_ready()
    {
        Assert.Null(JobSender.WhyNotReady(new LaserSettings { LprQueue = "PS-ABCDEF-P1" }));
        Assert.Null(JobSender.WhyNotReady(new LaserSettings { SendMethod = "raw" }));        // raw needs no queue
        Assert.Null(JobSender.WhyNotReady(new LaserSettings { SendMethod = "RAW", LprQueue = "" }));
    }

    [Theory]
    [InlineData("PS-XXXXXX-P1")]    // the placeholder the settings file ships with
    [InlineData("")]
    [InlineData("   ")]
    public void Lpr_without_a_real_queue_name_is_not_ready(string queue)
    {
        string? reason = JobSender.WhyNotReady(new LaserSettings { LprQueue = queue });

        Assert.NotNull(reason);
        Assert.Contains("queue name has not been set yet", reason);
    }

    [Fact]
    public void No_address_is_not_ready()
    {
        Assert.Contains("address has not been set yet", JobSender.WhyNotReady(new LaserSettings { Host = " ", LprQueue = "PS-ABCDEF-P1" }));
    }

    [Fact]
    public void An_unknown_send_method_is_not_ready()
    {
        Assert.Contains("sendMethod must be", JobSender.WhyNotReady(new LaserSettings { SendMethod = "carrier pigeon" }));
    }

    [Fact]
    public void Send_refuses_with_the_same_reason()
    {
        LaserSettings settings = new();

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => JobSender.Send(settings, Job));

        Assert.StartsWith(JobSender.WhyNotReady(settings)!, error.Message);
        Assert.Equal("The print server's queue name has not been set yet.", JobSender.WhyNotReady(settings));
    }

    // ---- checking the connection without sending a job ----

    /// <summary>For a machine that never answers: the test waits this long every time.</summary>
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(400);

    /// <summary>For a machine that does answer: only a limit, since the check goes on as soon as the answer comes. Long, for a busy CI machine.</summary>
    private static readonly TimeSpan Plenty = TimeSpan.FromSeconds(10);

    private static IReadOnlyList<string> NoPages(string host) => [];

    [Fact]
    public void A_print_server_that_knows_our_queue_and_refuses_a_made_up_one_confirms()
    {
        using FakeQueueChecker server = FakeQueueChecker.Knowing("PS-ABCDEF-P1");
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = server.Port, LprQueue = "PS-ABCDEF-P1" };

        ConnectionCheck check = JobSender.CheckConnection(settings, Plenty, NoPages);

        Assert.True(check.Confirmed);
        Assert.Equal("The print server at 127.0.0.1 answered and knows the queue PS-ABCDEF-P1. Nothing was sent to the laser.", check.Message);
        Assert.Equal("PS-ABCDEF-P1 " + JobSender.MadeUpQueueName, string.Join(" ", server.Asked));
    }

    [Fact]
    public void The_check_cancels_what_it_opened_and_sends_nothing_else()
    {
        using FakeQueueChecker server = FakeQueueChecker.Knowing("PS-ABCDEF-P1");
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = server.Port, LprQueue = "PS-ABCDEF-P1" };

        JobSender.CheckConnection(settings, Plenty, NoPages);
        server.Dispose();               // waits for the last conversation to finish

        Assert.Equal(1, server.Aborted);
        Assert.Empty(server.Unexpected);
    }

    [Fact]
    public void A_print_server_that_does_not_know_the_queue_fails_the_check()
    {
        using FakeQueueChecker server = FakeQueueChecker.Knowing("PS-ABCDEF-P1");
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = server.Port, LprQueue = "PS-WRONG1-P1" };

        IOException error = Assert.Throws<IOException>(() => JobSender.CheckConnection(settings, Plenty, NoPages));

        Assert.Contains("did not accept the queue name PS-WRONG1-P1", error.Message);
        Assert.Equal("PS-WRONG1-P1", string.Join(" ", server.Asked));          // no point asking further
    }

    [Fact]
    public void A_machine_that_accepts_any_queue_name_does_not_confirm()
    {
        // What happened on Chris's network on 2026-12-04: a Windows PC at the laser's address said
        // yes to the invented queue "PS-12345-P1", and the check went green. It must not.
        using FakeQueueChecker windowsPc = FakeQueueChecker.AcceptingAnything();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = windowsPc.Port, LprQueue = "PS-12345-P1" };

        ConnectionCheck check = JobSender.CheckConnection(settings, Plenty, NoPages);

        Assert.False(check.Confirmed);
        Assert.Equal(
            "Something at 127.0.0.1 takes print jobs, but it accepts any queue name, even a made-up one, so that proves " +
            "nothing. Its own page does not show PS-12345-P1 either. This may not be the laser's print server. " +
            "Check the address and the queue name.", check.Message);
    }

    [Fact]
    public void A_print_server_that_accepts_any_name_still_confirms_if_its_own_page_shows_our_queue()
    {
        // In case the TRENDnet box turns out not to check names: its setup page is then the evidence.
        using FakeQueueChecker server = FakeQueueChecker.AcceptingAnything();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = server.Port, LprQueue = "PS-ABCDEF-P1" };

        ConnectionCheck check = JobSender.CheckConnection(settings, Plenty, _ => ["PS-ABCDEF-P1"]);

        Assert.True(check.Confirmed);
        Assert.Contains("its own page shows the queue PS-ABCDEF-P1", check.Message);
    }

    [Fact]
    public void If_its_page_shows_a_different_queue_name_the_message_says_which()
    {
        using FakeQueueChecker server = FakeQueueChecker.AcceptingAnything();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = server.Port, LprQueue = "PS-abcdef-P1" };

        ConnectionCheck check = JobSender.CheckConnection(settings, Plenty, _ => ["PS-ABCDEF-P1"]);

        Assert.False(check.Confirmed);                              // capital letters matter
        Assert.Contains("Its own page shows PS-ABCDEF-P1 instead.", check.Message);
    }

    [Fact]
    public void The_pages_are_only_read_when_the_queue_answers_settle_nothing()
    {
        using FakeQueueChecker server = FakeQueueChecker.Knowing("PS-ABCDEF-P1");
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = server.Port, LprQueue = "PS-ABCDEF-P1" };
        bool pagesRead = false;

        JobSender.CheckConnection(settings, Plenty, _ =>
        {
            pagesRead = true;
            return [];
        });

        Assert.False(pagesRead);
    }

    [Fact]
    public void Some_other_machine_that_takes_the_connection_but_is_not_a_print_server_fails_the_check()
    {
        // What happened on Chris's network: a Windows PC sat at the laser's address and accepted
        // the connection. It says nothing back, which a print server never does.
        using FakePrintServer notAPrintServer = FakePrintServer.Raw();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = notAPrintServer.Port, LprQueue = "PS-ABCDEF-P1" };

        IOException error = Assert.Throws<IOException>(() => JobSender.CheckConnection(settings, Short));

        Assert.Contains("does not answer like a print server", error.Message);
        Assert.Contains("Check the address", error.Message);
    }

    [Fact]
    public void Nothing_listening_fails_the_check_and_says_where()
    {
        int closedPort = PortWithNothingListening();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = closedPort, LprQueue = "PS-ABCDEF-P1" };

        IOException error = Assert.ThrowsAny<IOException>(() => JobSender.CheckConnection(settings, Short));

        Assert.Contains($"Could not reach 127.0.0.1 on port {closedPort}", error.Message);
    }

    [Theory]
    [InlineData("PS-XXXXXX-P1")]
    [InlineData("")]
    public void Without_a_real_queue_name_the_check_cannot_confirm_and_says_so(string queue)
    {
        using FakePrintServer server = FakePrintServer.Raw();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = server.Port, LprQueue = queue };

        ConnectionCheck check = JobSender.CheckConnection(settings, Short);
        server.WaitUntilDone();

        Assert.False(check.Confirmed);
        Assert.Contains("the queue name is not set", check.Message);
        Assert.Empty(server.Data);                  // connected and hung up, nothing written
    }

    [Fact]
    public void Raw_can_only_say_that_something_answers()
    {
        using FakePrintServer server = FakePrintServer.Raw();
        LaserSettings settings = new() { Host = "127.0.0.1", SendMethod = "raw", RawPort = server.Port };

        ConnectionCheck check = JobSender.CheckConnection(settings, Short);
        server.WaitUntilDone();

        Assert.False(check.Confirmed);
        Assert.Contains($"Something answers at 127.0.0.1 on port {server.Port}", check.Message);
        Assert.Empty(server.Data);
    }

    [Fact]
    public void CheckConnection_refuses_an_unknown_send_method()
    {
        Assert.Throws<InvalidOperationException>(() => JobSender.CheckConnection(new LaserSettings { SendMethod = "carrier pigeon" }));
    }

    /// <summary>A port on this machine that was free a moment ago and has nothing listening on it.</summary>
    private static int PortWithNothingListening()
    {
        System.Net.Sockets.TcpListener listener = new(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    // ---- trying again: only while nothing has gone out ----

    private static readonly LaserSettings Ready = new() { Host = "10.0.0.7", LprQueue = "PS-ABCDEF-P1" };

    private static SendFailedException NoAnswer() =>
        new("Could not reach 10.0.0.7 on port 515. Nothing answered at that address.", nothingWasSent: true, worthRetrying: true, detail: "TimedOut");

    /// <summary>A plan that does not really wait, and writes down how long it would have.</summary>
    private static RetryPlan Plan(List<TimeSpan> waited, params int[] seconds) =>
        new(seconds.Select(s => TimeSpan.FromSeconds(s)).ToList()) { Pause = waited.Add };

    [Fact]
    public void A_send_that_works_first_time_takes_one_try_and_says_nothing()
    {
        List<SendProgress> said = [];

        SendOutcome outcome = JobSender.Send(Ready, Job, said.Add, RetryPlan.Default, (_, _) => { });

        Assert.Equal(1, outcome.Tries);
        Assert.Empty(said);
    }

    [Fact]
    public void No_answer_is_tried_again_after_the_planned_waits_until_it_works()
    {
        List<TimeSpan> waited = [];
        List<SendProgress> said = [];
        int calls = 0;

        SendOutcome outcome = JobSender.Send(Ready, Job, said.Add, Plan(waited, 3, 6, 12), (_, _) =>
        {
            if (++calls < 3) throw NoAnswer();
        });

        Assert.Equal(3, outcome.Tries);
        Assert.Equal([TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(6)], waited);
        Assert.Equal(
            "No answer from the print server at 10.0.0.7 yet. Trying again in 3 seconds (try 2 of 4).", said[0].Message);
        Assert.Equal(
            "No answer from the print server at 10.0.0.7 yet. Trying again in 6 seconds (try 3 of 4).", said[1].Message);
        Assert.Contains("TimedOut", said[0].Detail);        // the technical cause is kept for the log
    }

    [Fact]
    public void After_the_last_try_it_gives_up_and_says_how_long_it_tried()
    {
        List<TimeSpan> waited = [];
        int calls = 0;

        SendFailedException error = Assert.Throws<SendFailedException>(
            () => JobSender.Send(Ready, Job, null, Plan(waited, 3, 6, 12), (_, _) => { calls++; throw NoAnswer(); }));

        Assert.Equal(4, calls);
        Assert.Equal(4, error.Tries);
        Assert.Equal(3, waited.Count);
        Assert.StartsWith("Could not reach 10.0.0.7 on port 515. Nothing answered at that address. Tried 4 times over ", error.Message);
        Assert.True(error.NothingWasSent);
    }

    [Fact]
    public void A_job_that_may_have_partly_arrived_is_never_sent_again()
    {
        List<TimeSpan> waited = [];
        int calls = 0;

        SendFailedException error = Assert.Throws<SendFailedException>(() => JobSender.Send(Ready, Job, null, Plan(waited, 3, 6, 12),
            (_, _) => { calls++; throw SendFailedException.MayHaveArrived("connection reset"); }));

        Assert.Equal(1, calls);
        Assert.Empty(waited);
        Assert.Contains("Look at the laser's panel", error.Message);
    }

    [Fact]
    public void A_refusal_is_not_tried_again_because_waiting_will_not_change_it()
    {
        List<TimeSpan> waited = [];
        int calls = 0;

        Assert.Throws<SendFailedException>(() => JobSender.Send(Ready, Job, null, Plan(waited, 3, 6, 12), (_, _) =>
        {
            calls++;
            throw new SendFailedException("The print server refused the job.", nothingWasSent: true, worthRetrying: false);
        }));

        Assert.Equal(1, calls);
        Assert.Empty(waited);
    }

    [Fact]
    public void Trying_once_is_a_plan_too()
    {
        int calls = 0;

        Assert.Throws<SendFailedException>(
            () => JobSender.Send(Ready, Job, null, RetryPlan.Once, (_, _) => { calls++; throw NoAnswer(); }));

        Assert.Equal(1, calls);
    }

    [Fact]
    public void The_default_plan_is_four_tries_inside_a_minute()
    {
        Assert.Equal(3, RetryPlan.Default.Waits.Count);
        Assert.True(RetryPlan.Default.Waits.Sum(w => w.TotalSeconds) + 4 * 8 < 60);
    }

    [Fact]
    public void Settings_that_cannot_send_are_refused_before_any_try()
    {
        int calls = 0;

        Assert.Throws<InvalidOperationException>(
            () => JobSender.Send(new LaserSettings(), Job, null, RetryPlan.Default, (_, _) => calls++));

        Assert.Equal(0, calls);
    }
}
