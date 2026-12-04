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

    // ---- checking the connection without sending anything ----

    [Theory]
    [InlineData("lpr")]
    [InlineData("raw")]
    public void CheckConnection_reaches_the_print_server_and_sends_it_nothing(string method)
    {
        using FakePrintServer server = FakePrintServer.Raw();       // records every byte that arrives
        LaserSettings settings = new() { Host = "127.0.0.1", SendMethod = method, LprPort = server.Port, RawPort = server.Port };

        string message = JobSender.CheckConnection(settings);
        server.WaitUntilDone();

        Assert.Equal($"Reached 127.0.0.1 on port {server.Port}. Nothing was sent to the laser.", message);
        Assert.Empty(server.Data);
    }

    [Fact]
    public void CheckConnection_uses_the_port_that_goes_with_the_send_method()
    {
        using FakePrintServer lpr = FakePrintServer.Raw();
        int closedPort = PortWithNothingListening();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = lpr.Port, RawPort = closedPort };

        Assert.Contains($"port {lpr.Port}", JobSender.CheckConnection(settings));

        settings.SendMethod = "raw";
        Assert.Throws<IOException>(() => JobSender.CheckConnection(settings));
    }

    [Fact]
    public void CheckConnection_says_where_it_could_not_get_to()
    {
        int closedPort = PortWithNothingListening();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = closedPort };

        IOException error = Assert.Throws<IOException>(() => JobSender.CheckConnection(settings));

        Assert.Contains($"Could not reach 127.0.0.1 on port {closedPort}", error.Message);
    }

    [Fact]
    public void CheckConnection_does_not_need_the_queue_name()
    {
        // The placeholder queue name stops Send, but the address can still be checked.
        using FakePrintServer server = FakePrintServer.Raw();
        LaserSettings settings = new() { Host = "127.0.0.1", LprPort = server.Port };

        Assert.StartsWith("Reached 127.0.0.1", JobSender.CheckConnection(settings));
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
}
