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
}
