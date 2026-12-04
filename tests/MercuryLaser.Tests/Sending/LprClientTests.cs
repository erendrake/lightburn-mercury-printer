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

    [Theory]
    [InlineData(1, "open queue")]
    [InlineData(2, "announce control file")]
    [InlineData(3, "control file")]
    [InlineData(4, "announce job")]
    [InlineData(5, "job data")]
    public void A_refusal_says_which_step_failed_and_what_to_check(int step, string stepName)
    {
        using FakePrintServer server = FakePrintServer.Lpd(refuseAtStep: step);

        IOException error = Assert.Throws<IOException>(() => LprClient.Send("127.0.0.1", server.Port, "wrong", Job));

        Assert.Contains($"\"{stepName}\"", error.Message);
        Assert.Contains("Check the queue name", error.Message);
    }

    [Fact]
    public void Nobody_listening_is_reported_with_the_address_and_port()
    {
        int unusedPort;
        using (FakePrintServer server = FakePrintServer.Raw())
        {
            unusedPort = server.Port;
        }

        IOException error = Assert.Throws<IOException>(() => LprClient.Send("127.0.0.1", unusedPort, "q", Job));
        Assert.Contains($"Could not reach 127.0.0.1 on port {unusedPort}", error.Message);
    }
}
