using System.Diagnostics;
using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Sending;

public class LprClientTests
{
    private static readonly byte[] Job = [0x1B, (byte)'%', (byte)'N', 0x00, 0xFF, 0x0A, 0x0D, 0x00, (byte)'P', (byte)'G', (byte)';'];

    [Fact]
    public void The_job_arrives_byte_for_byte()
    {
        using FakePrintServer server = FakePrintServer.Lpd();

        LprClient.Send("127.0.0.1", server.Port, "PS-123456-P1", Job);
        server.WaitUntilDone();

        Assert.Equal(Job, server.Data);
    }

    [Fact]
    public void The_queue_name_is_sent_first()
    {
        using FakePrintServer server = FakePrintServer.Lpd();

        LprClient.Send("127.0.0.1", server.Port, "PS-123456-P1", Job);
        server.WaitUntilDone();

        Assert.Equal("PS-123456-P1", server.Queue);
    }

    [Fact]
    public void The_control_file_asks_for_the_data_to_be_printed_raw()
    {
        using FakePrintServer server = FakePrintServer.Lpd();

        LprClient.Send("127.0.0.1", server.Port, "PS-123456-P1", Job);
        server.WaitUntilDone();

        // "l" is LPD's "print this file as it is, control characters and all".
        string[] lines = server.ControlFile.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("H", lines[0]);
        Assert.Equal("Plaser", lines[1]);
        Assert.Equal($"l{server.DataFileName}", lines[3]);
        Assert.Equal($"U{server.DataFileName}", lines[4]);
        Assert.StartsWith("dfA", server.DataFileName);
    }

    [Fact]
    public void A_large_job_arrives_whole()
    {
        byte[] large = new byte[300_000];
        new Random(1).NextBytes(large);
        using FakePrintServer server = FakePrintServer.Lpd();

        LprClient.Send("127.0.0.1", server.Port, "q", large);
        server.WaitUntilDone();

        Assert.Equal(large, server.Data);
    }

    // ---- a slow print server is fine, a stopped one is not ----

    [Fact]
    public void A_slow_print_server_may_take_longer_than_the_limit_over_the_whole_job()
    {
        byte[] large = new byte[1_000_000];
        new Random(3).NextBytes(large);
        TimeSpan limit = TimeSpan.FromSeconds(1);
        using FakePrintServer server = FakePrintServer.SlowLpd(pausePerPiece: TimeSpan.FromMilliseconds(100));

        Stopwatch clock = Stopwatch.StartNew();
        LprClient.Send("127.0.0.1", server.Port, "q", large, stallLimit: limit);
        TimeSpan took = clock.Elapsed;
        server.WaitUntilDone();

        Assert.True(took > 2 * limit, $"The send took only {took.TotalSeconds:0.0} s, so this proves nothing.");
        Assert.Equal(large, server.Data);
    }

    [Fact]
    public void A_print_server_that_stops_taking_the_job_ends_the_send_and_the_log_says_how_far_it_got()
    {
        byte[] large = new byte[4_000_000];
        List<int> shown = [];
        using FakePrintServer server = FakePrintServer.LpdThatStallsAfter(FakePrintServer.PieceSize);

        SendFailedException error = Assert.Throws<SendFailedException>(() =>
            LprClient.Send("127.0.0.1", server.Port, "q", large, stallLimit: TimeSpan.FromSeconds(1), percentSent: shown.Add));

        Assert.False(error.NothingWasSent);
        Assert.False(error.WorthRetrying);
        Assert.Contains("Look at the laser's panel", error.Message);
        Assert.True(shown[^1] < 50, $"It said {shown[^1]}% of a job that had barely started.");
        Assert.Matches(@"after [\d,.\s]+ of [\d,.\s]+ bytes", error.Detail);
    }

    [Theory]
    [InlineData(1, "open queue")]
    [InlineData(2, "announce control file")]
    [InlineData(3, "control file")]
    [InlineData(4, "announce job")]
    public void A_refusal_says_which_step_failed_and_what_to_check(int step, string stepName)
    {
        using FakePrintServer server = FakePrintServer.Lpd(refuseAtStep: step);

        SendFailedException error = Assert.Throws<SendFailedException>(() => LprClient.Send("127.0.0.1", server.Port, "wrong", Job));

        Assert.Contains($"\"{stepName}\"", error.Message);
        Assert.Contains("Check the queue name", error.Message);
        Assert.True(error.NothingWasSent);          // the job's own bytes had not started
        Assert.False(error.WorthRetrying);          // a "no" will still be a "no" in ten seconds
    }

    // ---- how far the job got decides what is safe to do next ----

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_connection_dropped_before_the_job_started_sent_nothing_and_is_worth_another_try(int step)
    {
        using FakePrintServer server = FakePrintServer.LpdThatHangsUpAt(step);

        SendFailedException error = Assert.Throws<SendFailedException>(() => LprClient.Send("127.0.0.1", server.Port, "q", Job));

        Assert.True(error.NothingWasSent);
        Assert.True(error.WorthRetrying);
        Assert.Contains("Nothing reached the laser", error.Message);
        Assert.Empty(server.Data);
    }

    [Fact]
    public void A_connection_dropped_after_the_job_went_out_is_never_called_safe_to_repeat()
    {
        using FakePrintServer server = FakePrintServer.LpdThatHangsUpAt(5);

        SendFailedException error = Assert.Throws<SendFailedException>(() => LprClient.Send("127.0.0.1", server.Port, "q", Job));

        Assert.False(error.NothingWasSent);
        Assert.False(error.WorthRetrying);
        Assert.Equal(
            "The connection to the print server broke while the job was going to the laser. Part of it may have " +
            "arrived. Look at the laser's panel: if the job is listed there, delete it. Then send again.", error.Message);
        server.WaitUntilDone();
        Assert.Equal(Job, server.Data);             // and here it really did arrive
    }

    [Fact]
    public void A_no_after_the_job_went_out_is_treated_the_same_way()
    {
        using FakePrintServer server = FakePrintServer.Lpd(refuseAtStep: 5);

        SendFailedException error = Assert.Throws<SendFailedException>(() => LprClient.Send("127.0.0.1", server.Port, "q", Job));

        Assert.False(error.NothingWasSent);
        Assert.Contains("Look at the laser's panel", error.Message);
    }

    [Fact]
    public void Nobody_listening_is_reported_with_the_address_and_port()
    {
        int unusedPort;
        using (FakePrintServer server = FakePrintServer.Raw())
        {
            unusedPort = server.Port;
        }

        SendFailedException error = Assert.Throws<SendFailedException>(() => LprClient.Send("127.0.0.1", unusedPort, "q", Job));
        Assert.Contains($"Could not reach 127.0.0.1 on port {unusedPort}", error.Message);
    }

    [Fact]
    public void A_failed_connection_is_explained_in_our_words_not_the_systems()
    {
        int unusedPort;
        using (FakePrintServer server = FakePrintServer.Raw())
        {
            unusedPort = server.Port;
        }

        SendFailedException error = Assert.Throws<SendFailedException>(() => LprClient.Send("127.0.0.1", unusedPort, "q", Job));

        // This machine is there but nothing listens on the port: the connection is refused.
        Assert.Equal(
            $"Could not reach 127.0.0.1 on port {unusedPort}. Something answered at that address, but it does not take " +
            "jobs there. The address under Settings may belong to another machine, or the send method may be wrong " +
            "for this print server.", error.Message);
        Assert.True(error.NothingWasSent);
        Assert.False(error.WorthRetrying);          // it answered, and the answer was no
        Assert.Contains("ConnectionRefused", error.Detail);     // the system's own words go to the log
    }
}
