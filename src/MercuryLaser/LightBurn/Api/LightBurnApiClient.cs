using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MercuryLaser.Conversion;

namespace MercuryLaser.LightBurn.Api;

/// <summary>
/// Talks to the local HTTP API that LightBurn 2.2 and later serve while they are open
/// (a "Labs" feature: it may change between LightBurn versions). We only read: which
/// file is open, whether it has unsaved changes, the size and name of the machine
/// LightBurn is set up for, and the units it shows speeds in. The API cannot give us the drawing itself, so the file is
/// still read from disk.
///
/// Contract: https://github.com/LightBurnSoftware/LightBurn-REST (docs/openapi.yaml).
/// </summary>
public sealed class LightBurnApiClient : IDisposable
{
    /// <summary>LightBurn's fixed port on this computer.</summary>
    public static readonly Uri DefaultAddress = new("http://127.0.0.1:19520/");

    /// <summary>LightBurn shows its permission dialog for 30 seconds, then declines by itself.</summary>
    private static readonly TimeSpan PairingTimeout = TimeSpan.FromSeconds(40);

    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(3);

    private readonly HttpClient _http;
    private readonly Func<DateTimeOffset> _clock;

    public LightBurnApiClient() : this(new SocketsHttpHandler(), DefaultAddress, () => DateTimeOffset.UtcNow)
    {
    }

    /// <summary>For tests: any handler, address and clock.</summary>
    public LightBurnApiClient(HttpMessageHandler handler, Uri address, Func<DateTimeOffset> clock)
    {
        _http = new HttpClient(handler) { BaseAddress = address, Timeout = Timeout.InfiniteTimeSpan };
        _clock = clock;
    }

    /// <summary>
    /// What we ask LightBurn for when pairing. "project" reads the open file and machine;
    /// "state" reads the display units (GET /api/units). Both are read-only.
    /// </summary>
    public static readonly string[] Capabilities = ["project", "state"];

    /// <summary>
    /// Asks LightBurn for permission to read project information and its display units. LightBurn shows a dialog
    /// naming <paramref name="applicationName"/>; the call waits until the person answers.
    /// Returns the secret to keep and pass to later calls.
    /// </summary>
    public string Pair(string applicationName)
    {
        string body = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["application_name"] = applicationName,
            ["capabilities"] = Capabilities,
        });
        using HttpRequestMessage request = new(HttpMethod.Post, "api/connect")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        using HttpResponseMessage response = Send(request, PairingTimeout);

        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new LightBurnApiException(LightBurnApiProblem.Declined,
                "LightBurn did not give permission. Click Allow in LightBurn's dialog within 30 seconds.");
        }
        using JsonDocument json = ReadJson(response);
        string? secret = json.RootElement.TryGetProperty("secret", out JsonElement value) ? value.GetString() : null;
        return !string.IsNullOrEmpty(secret)
            ? secret
            : throw new LightBurnApiException(LightBurnApiProblem.Unexpected, "LightBurn approved but sent no secret.");
    }

    /// <summary>Asks LightBurn which drawing is open. <paramref name="secret"/> comes from <see cref="Pair"/>.</summary>
    public OpenProjectInfo GetOpenProject(string secret)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "api/project");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", LightBurnApiToken.Compute(secret, _clock()));
        using HttpResponseMessage response = Send(request, QueryTimeout);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new LightBurnApiException(LightBurnApiProblem.NotAuthorized,
                "LightBurn no longer recognises this program. Give it permission again.");
        }
        using JsonDocument json = ReadJson(response);
        JsonElement root = json.RootElement;
        return new OpenProjectInfo(
            FileName: root.TryGetProperty("filename", out JsonElement name) ? name.GetString() ?? "" : "",
            Modified: root.TryGetProperty("modified", out JsonElement modified) && modified.ValueKind == JsonValueKind.True,
            ShapeCount: root.TryGetProperty("shape_count", out JsonElement count) && count.TryGetInt32(out int shapes) ? shapes : 0,
            Device: ReadDevice(root),
            Units: ReadProjectUnits(root));
    }

    /// <summary>
    /// Asks LightBurn which units it shows speeds and distances in (GET /api/units). Null
    /// when it cannot say: an older pairing without the "state" permission is refused, and
    /// an unknown answer is not guessed at. Never throws for LightBurn's answer, because
    /// following a file must not fail over how numbers are shown. Still throws if LightBurn
    /// is closed.
    /// </summary>
    public DisplayUnits? GetUnits(string secret)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "api/units");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", LightBurnApiToken.Compute(secret, _clock()));
        using HttpResponseMessage response = Send(request, QueryTimeout);
        if (!response.IsSuccessStatusCode) return null;
        try
        {
            using Stream body = response.Content.ReadAsStream();
            using JsonDocument json = JsonDocument.Parse(body);
            JsonElement root = json.RootElement;
            return root.ValueKind == JsonValueKind.Object
                ? DisplayUnits.FromApiNames(StringOrNull(root, "units"), StringOrNull(root, "distance_units"))
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// For `mercury lightburn` only: the status code and body LightBurn sends for a GET of
    /// <paramref name="apiPath"/> (for example "api/project"), exactly as sent. Shows what
    /// LightBurn reports beyond what we read, so a value can be judged before it is used.
    /// </summary>
    public string GetRawAnswer(string secret, string apiPath)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, apiPath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", LightBurnApiToken.Compute(secret, _clock()));
        using HttpResponseMessage response = Send(request, QueryTimeout);
        using StreamReader reader = new(response.Content.ReadAsStream());
        return $"{(int)response.StatusCode} {reader.ReadToEnd()}";
    }

    /// <summary>
    /// The units /api/project names under "units". A fallback for pairings without
    /// "state": its documentation does not promise fixed values here (the distance label
    /// is translated), so only names we know are taken.
    /// </summary>
    private static DisplayUnits? ReadProjectUnits(JsonElement root) =>
        root.TryGetProperty("units", out JsonElement units) && units.ValueKind == JsonValueKind.Object
            ? DisplayUnits.FromApiNames(StringOrNull(units, "speed"), StringOrNull(units, "distance"))
            : null;

    private static string? StringOrNull(JsonElement owner, string property) =>
        owner.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public void Dispose() => _http.Dispose();

    /// <summary>
    /// The device's name and working-area size, as reported, with the distance units
    /// LightBurn says the person works in. Nothing is converted here.
    /// </summary>
    private static LightBurnDeviceInfo? ReadDevice(JsonElement root)
    {
        bool hasDevice = root.TryGetProperty("device", out JsonElement device) && device.ValueKind == JsonValueKind.Object;
        bool hasWorkspace = root.TryGetProperty("workspace", out JsonElement workspace) && workspace.ValueKind == JsonValueKind.Object;
        if (!hasDevice && !hasWorkspace) return null;

        string name = hasDevice && device.TryGetProperty("name", out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

        string distanceUnits = "";
        if (root.TryGetProperty("units", out JsonElement units) && units.ValueKind == JsonValueKind.Object
            && units.TryGetProperty("distance", out JsonElement distance) && distance.ValueKind == JsonValueKind.String)
        {
            distanceUnits = distance.GetString() ?? "";
        }

        double? width = null;
        double? height = null;
        if (hasWorkspace
            && workspace.TryGetProperty("machine_size", out JsonElement size) && size.ValueKind == JsonValueKind.Object
            && size.TryGetProperty("x", out JsonElement x) && x.ValueKind == JsonValueKind.Number
            && size.TryGetProperty("y", out JsonElement y) && y.ValueKind == JsonValueKind.Number)
        {
            width = x.GetDouble();
            height = y.GetDouble();
        }
        return new LightBurnDeviceInfo(name, width, height, distanceUnits);
    }

    private HttpResponseMessage Send(HttpRequestMessage request, TimeSpan timeout)
    {
        using CancellationTokenSource limit = new(timeout);
        try
        {
            return _http.Send(request, limit.Token);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            // Refused or no answer: nothing is listening on LightBurn's port.
            throw new LightBurnApiException(LightBurnApiProblem.NotRunning,
                "LightBurn is not answering. It needs to be open, and version 2.2 or newer.");
        }
    }

    private static JsonDocument ReadJson(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new LightBurnApiException(LightBurnApiProblem.Unexpected,
                $"LightBurn answered with an error ({(int)response.StatusCode}).");
        }
        try
        {
            using Stream body = response.Content.ReadAsStream();
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new LightBurnApiException(LightBurnApiProblem.Unexpected, "LightBurn's answer could not be read.");
        }
    }
}
