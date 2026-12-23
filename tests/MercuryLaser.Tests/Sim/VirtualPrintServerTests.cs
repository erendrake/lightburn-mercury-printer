using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Sending;
using MercuryLaser.Sim.Printing;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Sim;

/// <summary>Laser Send's own sending code against the simulator's print server, on this machine only.</summary>
public sealed class VirtualPrintServerTests : IDisposable
{
    private readonly ConcurrentQueue<byte[]> _arrived = new();
    private readonly VirtualPrintServer _server;

    public VirtualPrintServerTests()
    {
        _server = new VirtualPrintServer(VirtualPrintServer.DefaultQueue, 0, _arrived.Enqueue);
    }

    public void Dispose() => _server.Dispose();

    private LaserSettings Settings(string queue = VirtualPrintServer.DefaultQueue) =>
        new() { Host = "127.0.0.1", LprPort = _server.Port, LprQueue = queue };

    [Fact]
    public void Jobs_arrive_byte_for_byte_one_after_another()
    {
        byte[] job = TestFiles.Read(TestFiles.CapturedJob);

        JobSender.Send(Settings(), job);
        JobSender.Send(Settings(), job);

        Assert.Equal(2, _arrived.Count);
        Assert.All(_arrived, arrived => Assert.Equal(job, arrived));
    }

    [Fact]
    public void Check_connection_comes_out_green_and_sends_nothing()
    {
        ConnectionCheck check = JobSender.CheckConnection(Settings(), namesOnItsPages: _ => []);

        Assert.True(check.Confirmed);
        Assert.Empty(_arrived);
    }

    [Fact]
    public void Another_queue_name_is_refused()
    {
        Assert.Throws<SendFailedException>(() => JobSender.Send(Settings("PS-000000-P1"), TestFiles.Read(TestFiles.CapturedJob)));
        Assert.Empty(_arrived);
    }

    [Fact]
    public void A_sender_that_hangs_up_partway_leaves_no_job_and_the_next_one_gets_through()
    {
        using (TcpClient client = new("127.0.0.1", _server.Port))
        {
            NetworkStream stream = client.GetStream();
            stream.Write(Encoding.ASCII.GetBytes($"\x02{VirtualPrintServer.DefaultQueue}\n"));
            Assert.Equal(0, stream.ReadByte());
            stream.Write(Encoding.ASCII.GetBytes("\x03" + "1000 dfA\n"));
            Assert.Equal(0, stream.ReadByte());
            stream.Write(new byte[10]);
        }

        byte[] job = TestFiles.Read(TestFiles.CapturedJob);
        JobSender.Send(Settings(), job);
        Assert.Equal(job, Assert.Single(_arrived));
    }

    [Fact]
    public void A_slow_print_server_takes_its_time_and_still_gets_every_byte()
    {
        byte[] job = TestFiles.Read(TestFiles.CapturedJob);
        _server.BytesPerSecond = job.Length * 2;                        // half a second

        Stopwatch clock = Stopwatch.StartNew();
        JobSender.Send(Settings(), job);

        Assert.True(clock.Elapsed.TotalSeconds > 0.4, $"took {clock.Elapsed.TotalSeconds:0.00} s");
        Assert.Equal(job, Assert.Single(_arrived));
    }

    /// <summary>As dad's log has it for 2026-12-19: every try ends with the connection closed at "open queue".</summary>
    [Fact]
    public void A_stuck_print_server_hangs_up_before_it_answers()
    {
        _server.Stuck = true;
        using (TcpClient client = new("127.0.0.1", _server.Port))
        {
            NetworkStream stream = client.GetStream();
            stream.Write(Encoding.ASCII.GetBytes($"\x02{VirtualPrintServer.DefaultQueue}\n"));
            Assert.Equal(-1, stream.ReadByte());
        }

        _server.Stuck = false;
        JobSender.Send(Settings(), TestFiles.Read(TestFiles.CapturedJob));
        Assert.Single(_arrived);
    }

    [Fact]
    public void A_port_in_use_is_explained()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => new VirtualPrintServer("Q", _server.Port, _ => { }));
        Assert.Contains("in use", error.Message);
    }
}
