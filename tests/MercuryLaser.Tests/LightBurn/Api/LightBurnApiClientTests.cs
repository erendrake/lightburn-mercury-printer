using System.Net;
using System.Text.Json;
using MercuryLaser.Conversion;
using MercuryLaser.LightBurn.Api;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn.Api;

public class LightBurnApiClientTests
{
    private const string Secret = "aB3dE7fG9hJ1kL5m";
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1796300000);
    private const string TokenForNow = "f7c9e5a0d68a985e547b4f8e4e4d8873da8c14694f21655c7b88edb3b8dc01a4";

    private static LightBurnApiClient ClientFor(FakeLightBurnApi api) =>
        new(api, new Uri("http://127.0.0.1:19520/"), () => Now);

    private static LightBurnApiProblem ProblemFrom(Action call) =>
        Assert.Throws<LightBurnApiException>(call).Problem;

    // ---- which file is open ----

    [Fact]
    public void GetOpenProject_asks_for_the_project_with_this_minutes_token()
    {
        FakeLightBurnApi api = FakeLightBurnApi.WithProject("sign.lbrn2");
        using LightBurnApiClient client = ClientFor(api);

        client.GetOpenProject(Secret);

        RecordedRequest request = Assert.Single(api.Requests);
        Assert.Equal("GET", request.Method);
        Assert.Equal("/api/project", request.Path);
        Assert.Equal($"Bearer {TokenForNow}", request.Authorization);
    }

    [Fact]
    public void GetOpenProject_reads_the_filename_the_modified_flag_and_the_shape_count()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.WithProject("C:/Users/dad/Documents/sign.lbrn2", modified: true, shapeCount: 8));

        Assert.Equal(new OpenProjectInfo("C:/Users/dad/Documents/sign.lbrn2", Modified: true, ShapeCount: 8),
                     client.GetOpenProject(Secret));
    }

    [Fact]
    public void GetOpenProject_reads_the_machine_and_ignores_what_it_does_not_know()
    {
        // The shape of a real answer, per LightBurn's docs/openapi.yaml.
        const string Answer = """
            {
              "filename": "sign.lbrn2", "modified": false, "shape_count": 2,
              "units": { "distance": "mm", "speed": "mm/s" },
              "workspace": {
                "machine_size": { "x": 635, "y": 458 }, "workpiece_size": { "x": 635, "y": 458 },
                "workpiece_offset": { "x": 0, "y": 0 }, "machine_view": true
              },
              "device": { "name": "Mercury", "supports_z": false },
              "something_new": [1, 2, 3]
            }
            """;
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, Answer));

        Assert.Equal(new OpenProjectInfo("sign.lbrn2", false, 2, new LightBurnDeviceInfo("Mercury", 635, 458, "mm"),
                                         DisplayUnits.Default),
                     client.GetOpenProject(Secret));
    }

    [Theory]
    [InlineData("mm/s")]
    [InlineData("mm/min")]
    [InlineData("in/s")]
    [InlineData("in/min")]
    public void GetUnits_reads_the_units_LightBurn_shows(string units)
    {
        // The shape in LightBurn's docs/openapi.yaml: "units" is speed, "distance_units" is distance.
        FakeLightBurnApi api = FakeLightBurnApi.ByPath(
            new FakeAnswer("/api/units", HttpStatusCode.OK, $$"""{ "units": "{{units}}", "distance_units": "in" }"""));
        using LightBurnApiClient client = ClientFor(api);

        DisplayUnits? read = client.GetUnits(Secret);
        Assert.Equal(units, read?.Speed.Label);
        Assert.Equal(DistanceUnit.Inches, read?.Distance);
        Assert.Equal("GET", api.Requests.Single().Method);
        Assert.StartsWith("Bearer ", api.Requests.Single().Authorization);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "{}")]                     // an older pairing without "state"
    [InlineData(HttpStatusCode.OK, """{ "units": "furlongs/fortnight" }""")]
    [InlineData(HttpStatusCode.OK, """{ "distance_units": "cubits" }""")]
    [InlineData(HttpStatusCode.OK, "not json")]
    public void GetUnits_is_null_rather_than_a_guess_or_an_error(HttpStatusCode status, string json)
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.ByPath(new FakeAnswer("/api/units", status, json)));

        Assert.Null(client.GetUnits(Secret));
    }

    [Fact]
    public void GetUnits_keeps_the_part_it_knows_and_leaves_the_other_at_millimetres()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.ByPath(
            new FakeAnswer("/api/units", HttpStatusCode.OK, """{ "distance_units": "in" }""")));

        Assert.Equal(new DisplayUnits(SpeedUnit.MillimetresPerSecond, DistanceUnit.Inches), client.GetUnits(Secret));
    }

    [Fact]
    public void The_projects_distance_label_inches_is_taken_when_its_speed_label_is_not_known()
    {
        // Seen on Chris's PC: units.distance "in". What units.speed holds there is not known yet.
        const string Answer = """{ "filename": "a.lbrn2", "units": { "distance": "in", "speed": "?" } }""";
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, Answer));

        Assert.Equal(new DisplayUnits(SpeedUnit.MillimetresPerSecond, DistanceUnit.Inches), client.GetOpenProject(Secret).Units);
    }

    [Fact]
    public void GetRawAnswer_gives_the_status_and_body_exactly_as_sent()
    {
        const string Body = """{ "connected": false, "supports_z": true }""";
        FakeLightBurnApi api = FakeLightBurnApi.ByPath(new FakeAnswer("/api/status", HttpStatusCode.OK, Body));
        using LightBurnApiClient client = ClientFor(api);

        Assert.Equal("200 " + Body, client.GetRawAnswer(Secret, "api/status"));
        Assert.Equal("GET", api.Requests.Single().Method);
    }

    [Fact]
    public void A_project_speed_label_that_is_not_a_known_unit_is_ignored()
    {
        const string Answer = """{ "filename": "a.lbrn2", "units": { "distance": "Millimètres", "speed": "mm/sec" } }""";
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, Answer));

        Assert.Null(client.GetOpenProject(Secret).Units);
    }

    [Theory]
    [InlineData("in")]
    [InlineData("cm")]
    public void The_machine_size_is_passed_on_as_reported_with_the_units_named_not_converted(string units)
    {
        // What Chris's LightBurn 2.2.02 sent on 2026-12-03: millimetres, with the units given as inches.
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.WithMachine("sign.lbrn2", 635, 458, units, deviceName: "Murcury"));

        Assert.Equal(new LightBurnDeviceInfo("Murcury", 635, 458, units), client.GetOpenProject(Secret).Device);
    }

    [Fact]
    public void A_machine_size_without_units_is_still_read()
    {
        const string Answer = """{ "filename": "a.lbrn2", "device": { "name": "Mercury" }, "workspace": { "machine_size": { "x": 635, "y": 458 } } }""";
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, Answer));

        Assert.Equal(new LightBurnDeviceInfo("Mercury", 635, 458, ""), client.GetOpenProject(Secret).Device);
    }

    [Theory]
    [InlineData("""{ "filename": "a.lbrn2", "device": { "name": "Mercury" } }""")]                                              // no workspace
    [InlineData("""{ "filename": "a.lbrn2", "device": { "name": "Mercury" }, "workspace": { "machine_size": { "x": 635 } } }""")]
    [InlineData("""{ "filename": "a.lbrn2", "device": { "name": "Mercury" }, "workspace": { "machine_size": { "x": "wide", "y": 458 } } }""")]
    [InlineData("""{ "filename": "a.lbrn2", "device": { "name": "Mercury" }, "workspace": { "machine_size": "big" } }""")]
    public void A_machine_without_a_readable_size_keeps_its_name_only(string answer)
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, answer));

        Assert.Equal(new LightBurnDeviceInfo("Mercury", null, null), client.GetOpenProject(Secret).Device);
    }

    [Fact]
    public void A_size_without_a_device_name_is_still_read()
    {
        const string Answer = """{ "filename": "a.lbrn2", "units": { "distance": "mm" }, "workspace": { "machine_size": { "x": 300, "y": 200 } } }""";
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, Answer));

        Assert.Equal(new LightBurnDeviceInfo("", 300, 200, "mm"), client.GetOpenProject(Secret).Device);
    }

    [Fact]
    public void An_answer_that_says_nothing_about_the_machine_gives_no_device()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.WithProject("sign.lbrn2"));

        Assert.Null(client.GetOpenProject(Secret).Device);
    }

    [Fact]
    public void GetOpenProject_copes_with_fields_that_are_missing_or_null()
    {
        using LightBurnApiClient empty = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, "{}"));
        using LightBurnApiClient nulls = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, """{ "filename": null, "modified": null }"""));

        Assert.Equal(new OpenProjectInfo("", false, 0), empty.GetOpenProject(Secret));
        Assert.Equal(new OpenProjectInfo("", false, 0), nulls.GetOpenProject(Secret));
    }

    [Fact]
    public void A_401_means_permission_has_to_be_asked_again()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.Unauthorized, ""));

        Assert.Equal(LightBurnApiProblem.NotAuthorized, ProblemFrom(() => client.GetOpenProject(Secret)));
    }

    [Fact]
    public void Nothing_listening_means_LightBurn_is_not_running()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.NotListening());

        LightBurnApiException error = Assert.Throws<LightBurnApiException>(() => client.GetOpenProject(Secret));
        Assert.Equal(LightBurnApiProblem.NotRunning, error.Problem);
        Assert.Contains("LightBurn is not answering", error.Message);
    }

    [Fact]
    public void No_answer_in_time_also_counts_as_not_running()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.NeverAnswering());

        Assert.Equal(LightBurnApiProblem.NotRunning, ProblemFrom(() => client.GetOpenProject(Secret)));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public void Any_other_error_status_is_reported_with_its_number(HttpStatusCode status)
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(status));

        LightBurnApiException error = Assert.Throws<LightBurnApiException>(() => client.GetOpenProject(Secret));
        Assert.Equal(LightBurnApiProblem.Unexpected, error.Problem);
        Assert.Contains(((int)status).ToString(), error.Message);
    }

    [Fact]
    public void An_answer_that_is_not_json_is_reported_not_crashed_on()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, "<html>hello</html>"));

        Assert.Equal(LightBurnApiProblem.Unexpected, ProblemFrom(() => client.GetOpenProject(Secret)));
    }

    // ---- asking for permission ----

    [Fact]
    public void Pair_asks_for_read_only_project_access_under_our_name_and_returns_the_secret()
    {
        FakeLightBurnApi api = FakeLightBurnApi.Answering(HttpStatusCode.OK, """{ "status": "ok", "secret": "aB3dE7fG9hJ1kL5m" }""");
        using LightBurnApiClient client = ClientFor(api);

        string secret = client.Pair("Laser Send");

        Assert.Equal(Secret, secret);
        RecordedRequest request = Assert.Single(api.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/api/connect", request.Path);
        Assert.Equal("application/json", request.ContentType);
        Assert.Null(request.Authorization);

        using JsonDocument body = JsonDocument.Parse(request.Body);
        Assert.Equal("Laser Send", body.RootElement.GetProperty("application_name").GetString());
        Assert.Equal(new List<string?> { "project", "state" },
                     body.RootElement.GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()).ToList());
    }

    [Fact]
    public void Pair_reports_a_refusal_or_an_unanswered_dialog_with_advice()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.Forbidden));

        LightBurnApiException error = Assert.Throws<LightBurnApiException>(() => client.Pair("Laser Send"));
        Assert.Equal(LightBurnApiProblem.Declined, error.Problem);
        Assert.Contains("Click Allow", error.Message);
    }

    [Fact]
    public void Pair_without_LightBurn_running_says_so()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.NotListening());

        Assert.Equal(LightBurnApiProblem.NotRunning, ProblemFrom(() => client.Pair("Laser Send")));
    }

    [Theory]
    [InlineData("""{ "status": "ok" }""")]
    [InlineData("""{ "status": "ok", "secret": "" }""")]
    public void Pair_approved_but_with_no_secret_is_an_error(string answer)
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, answer));

        Assert.Equal(LightBurnApiProblem.Unexpected, ProblemFrom(() => client.Pair("Laser Send")));
    }

    [Fact]
    public void The_real_address_is_this_computer_only_on_LightBurns_fixed_port()
    {
        Assert.Equal("127.0.0.1", LightBurnApiClient.DefaultAddress.Host);
        Assert.Equal(19520, LightBurnApiClient.DefaultAddress.Port);
        Assert.Equal("http", LightBurnApiClient.DefaultAddress.Scheme);
    }

    [Fact]
    public void A_filename_that_is_not_text_counts_as_no_file()
    {
        using LightBurnApiClient client = ClientFor(FakeLightBurnApi.Answering(HttpStatusCode.OK, """{ "filename": 7 }"""));

        Assert.Equal("", client.GetOpenProject(Secret).FileName);
    }
}
