using MercuryLaser.Configuration;
using MercuryLaser.Sending;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Sending;

public sealed class SendRunnerTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly SendLog _log;
    private readonly ActivityLog _activity;

    public SendRunnerTests()
    {
        _log = new SendLog(_folder.Path);
        _activity = new ActivityLog(_folder.File("activity.log"));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_send_reaches_the_server_and_both_logs()
    {
        using FakePrintServer server = FakePrintServer.Raw();
        LaserSettings settings = new() { Host = "127.0.0.1", SendMethod = SendMethod.Raw, RawPort = server.Port };

        SendResult result = new SendRunner(_log, _activity, "mercury").Send(settings, [1, 2, 3], "the report", "sign.lbrn2", "/drawings/sign.lbrn2");
        server.WaitUntilDone();

        Assert.True(result.Sent);
        Assert.Equal([1, 2, 3], server.Data);
        SendRecord record = Assert.Single(_log.Read());
        Assert.True(record.Sent);
        Assert.Equal("/drawings/sign.lbrn2", record.File);
        Assert.Equal($"127.0.0.1 (raw port {server.Port})", record.Target);
        string[] diary = File.ReadAllLines(_activity.Path);
        Assert.Contains("mercury: Sending sign.lbrn2, 3 bytes, to 127.0.0.1", diary[0]);
        Assert.Contains("mercury: Sent, in", diary[1]);
    }

    [Theory]
    [InlineData(SendMethod.Lpr)]
    [InlineData(SendMethod.Raw)]
    public void The_percentage_climbs_from_0_to_99_and_stays_out_of_the_diary(SendMethod method)
    {
        using FakePrintServer server = method == SendMethod.Lpr ? FakePrintServer.Lpd() : FakePrintServer.Raw();
        LaserSettings settings = new()
        {
            Host = "127.0.0.1", SendMethod = method, RawPort = server.Port, LprPort = server.Port, LprQueue = "q",
        };
        List<int> shown = [];

        SendResult result = new SendRunner(_log, _activity).Send(settings, new byte[500_000], "", "big.lbrn2", "big.lbrn2",
                                                                 percentSent: shown.Add);
        server.WaitUntilDone();

        Assert.True(result.Sent);
        Assert.Equal(0, shown[0]);
        Assert.Equal(99, shown[^1]);
        Assert.True(shown.Count > 20, $"Only {shown.Count} steps.");
        Assert.Equal(shown.Distinct().Order(), shown);
        Assert.Equal(2, File.ReadAllLines(_activity.Path).Length);
    }

    [Fact]
    public void Settings_that_cannot_send_are_a_failure_on_record_not_an_exception()
    {
        SendResult result = new SendRunner(_log, _activity).Send(new LaserSettings(), [1], "", "sign.lbrn2", "sign.lbrn2");

        Assert.False(result.Sent);
        Assert.Contains("queue name has not been set", result.Failure!.Message);
        Assert.False(Assert.Single(_log.Read()).Sent);
        Assert.Contains("Not sent: The print server's queue name", File.ReadAllLines(_activity.Path)[^1]);
    }
}
