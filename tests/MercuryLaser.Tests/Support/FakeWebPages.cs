using System.Net;

namespace MercuryLaser.Tests.Support;

/// <summary>
/// A stand-in for a small web server such as the print server's setup pages. It answers
/// from a list of pages and never touches the network. Paths not listed give "not found".
/// </summary>
internal sealed class FakeWebPages : HttpMessageHandler
{
    private readonly Dictionary<string, string> _pages = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Set to make every page ask for a password.</summary>
    public bool AsksForPassword { get; init; }

    /// <summary>Set to behave as if nothing is listening at the address.</summary>
    public bool NothingThere { get; init; }

    /// <summary>The paths that were asked for, in order.</summary>
    public List<string> Asked { get; } = [];

    public FakeWebPages With(string path, string html)
    {
        _pages[path] = html;
        return this;
    }

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (NothingThere) throw new HttpRequestException("No connection could be made.");

        string path = request.RequestUri!.AbsolutePath;
        Asked.Add($"{request.RequestUri.Host}{path}");
        if (AsksForPassword) return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        return _pages.TryGetValue(path, out string? html)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(Send(request, cancellationToken));
}
