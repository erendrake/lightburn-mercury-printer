using System.Net;
using System.Text;

namespace MercuryLaser.Tests.Support;

/// <summary>
/// Stands in for LightBurn's local API without opening any network connection: it plugs
/// into HttpClient where the real network code would be, records each request, and answers
/// with whatever the test set up. No test ever talks to a real LightBurn.
/// </summary>
internal sealed class FakeLightBurnApi : HttpMessageHandler
{
    private readonly Func<RecordedRequest, HttpResponseMessage> _respond;

    private FakeLightBurnApi(Func<RecordedRequest, HttpResponseMessage> respond) => _respond = respond;

    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>Answers every request with this status and JSON body.</summary>
    public static FakeLightBurnApi Answering(HttpStatusCode status, string json = "{}") =>
        new(_ => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    /// <summary>Answers /api/project the way LightBurn does for an open drawing.</summary>
    public static FakeLightBurnApi WithProject(string filename, bool modified = false, int shapeCount = 3) =>
        Answering(HttpStatusCode.OK,
            $$"""{ "filename": {{System.Text.Json.JsonSerializer.Serialize(filename)}}, "modified": {{(modified ? "true" : "false")}}, "shape_count": {{shapeCount}} }""");

    /// <summary>
    /// Answers /api/project with a file and the machine LightBurn is set up for. The size is
    /// given the way LightBurn gives it: in whatever units the person works in.
    /// </summary>
    public static FakeLightBurnApi WithMachine(string filename, double width, double height,
                                               string units = "mm", string deviceName = "Mercury") =>
        Answering(HttpStatusCode.OK,
            $$"""
            {
              "filename": {{System.Text.Json.JsonSerializer.Serialize(filename)}}, "modified": false, "shape_count": 3,
              "units": { "distance": "{{units}}", "speed": "mm/s" },
              "workspace": { "machine_size": { "x": {{width.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, "y": {{height.ToString(System.Globalization.CultureInfo.InvariantCulture)}} }, "machine_view": true },
              "device": { "name": {{System.Text.Json.JsonSerializer.Serialize(deviceName)}}, "supports_z": false }
            }
            """);

    /// <summary>
    /// Answers each path (for example "/api/units") with its own status and JSON, the way
    /// LightBurn answers different calls. Any other path gets 404.
    /// </summary>
    public static FakeLightBurnApi ByPath(params FakeAnswer[] answers) =>
        new(request => answers.FirstOrDefault(a => a.Path == request.Path) is FakeAnswer answer
            ? new HttpResponseMessage(answer.Status) { Content = new StringContent(answer.Json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound));

    /// <summary>Behaves as if nothing is listening: LightBurn is closed.</summary>
    public static FakeLightBurnApi NotListening() =>
        new(_ => throw new HttpRequestException("Connection refused"));

    /// <summary>Behaves as if LightBurn never answers.</summary>
    public static FakeLightBurnApi NeverAnswering() =>
        new(_ => throw new TaskCanceledException());

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string body = "";
        if (request.Content is not null)
        {
            using StreamReader reader = new(request.Content.ReadAsStream(cancellationToken));
            body = reader.ReadToEnd();
        }
        RecordedRequest recorded = new(
            request.Method.Method,
            request.RequestUri?.AbsolutePath ?? "",
            request.Headers.Authorization?.ToString(),
            request.Content?.Headers.ContentType?.MediaType,
            body);
        Requests.Add(recorded);
        return _respond(recorded);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(Send(request, cancellationToken));
}
