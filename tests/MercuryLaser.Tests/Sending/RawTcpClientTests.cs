using System.Diagnostics;
using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Sending;

public class RawTcpClientTests
{
    [Fact]
    public void The_job_arrives_byte_for_byte_and_the_connection_is_closed()
    {
        byte[] job = new byte[100_000];
        new Random(2).NextBytes(job);
        using FakePrintServer server = FakePrintServer.Raw();

        RawTcpClient.Send("127.0.0.1", server.Port, job);
        server.WaitUntilDone();          // only returns once the sender has closed its side

        Assert.Equal(job, server.Data);
    }

    [Fact]
    public void A_slow_print_server_may_take_longer_than_the_limit_over_the_whole_job()
    {
        byte[] job = new byte[1_000_000];
        new Random(4).NextBytes(job);
        TimeSpan limit = TimeSpan.FromSeconds(1);
        using FakePrintServer server = FakePrintServer.SlowRaw(pausePerPiece: TimeSpan.FromMilliseconds(100));

        Stopwatch clock = Stopwatch.StartNew();
        RawTcpClient.Send("127.0.0.1", server.Port, job, stallLimit: limit);
        TimeSpan took = clock.Elapsed;
        server.WaitUntilDone();

        Assert.True(took > 2 * limit, $"The send took only {took.TotalSeconds:0.0} s, so this proves nothing.");
        Assert.Equal(job, server.Data);
    }
}
