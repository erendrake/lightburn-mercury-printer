using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using MercuryLaser.Configuration;

namespace MercuryLaser.Sending;

/// <summary>
/// Looks for the print server's queue name on the print server's own web pages, so nobody
/// has to copy it by hand.
///
/// TRENDnet's print servers show the name (they call it the Port Name) on their setup
/// pages, and it always has the same shape: PS-, six letters or digits, -P1. We have never
/// seen those pages, so this does not go to one known page. It opens the front page,
/// follows the links and frames on it (same machine only, a limited number), and looks
/// for anything of that shape. It only reads pages. It changes nothing on the print server.
/// </summary>
public sealed partial class QueueNameFinder : IDisposable
{
    private const int MostPages = 25;
    private const int LargestPageBytes = 512 * 1024;

    private readonly HttpClient _http;

    public QueueNameFinder() : this(new HttpClientHandler { AllowAutoRedirect = true })
    {
    }

    /// <summary>For tests: answers come from <paramref name="handler"/> instead of the network.</summary>
    public QueueNameFinder(HttpMessageHandler handler)
    {
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(4) };
    }

    /// <summary>Every queue name in a piece of text, each once, in the order they appear.</summary>
    public static IReadOnlyList<string> NamesIn(string text) =>
        QueueNameShape().Matches(text)
            .Select(match => match.Value)
            .Where(name => !name.Contains(LaserSettings.UnsetQueueMark, StringComparison.OrdinalIgnoreCase))    // "PS-xxxxxx-P1" in help text
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// The queue names shown on the print server's pages. Empty if none were found.
    /// Throws <see cref="IOException"/> if the front page cannot be opened at all.
    /// </summary>
    public IReadOnlyList<string> Find(string host)
    {
        Uri start = new($"http://{host.Trim()}/");
        Queue<Uri> toRead = new([start]);
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase) { start.AbsoluteUri };

        for (int pagesRead = 0; toRead.Count > 0 && pagesRead < MostPages; pagesRead++)
        {
            Uri page = toRead.Dequeue();
            string? text = Read(page, isFrontPage: page == start);
            if (text is null) continue;

            IReadOnlyList<string> names = NamesIn(text);
            if (names.Count > 0) return names;

            foreach (Uri link in LinksIn(text, page))
            {
                if (seen.Add(link.AbsoluteUri)) toRead.Enqueue(link);
            }
        }
        return [];
    }

    public void Dispose() => _http.Dispose();

    /// <summary>A page's text, or null if it could not be read. Only the front page failing is an error.</summary>
    private string? Read(Uri page, bool isFrontPage)
    {
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, page);
            using HttpResponseMessage response = _http.Send(request, HttpCompletionOption.ResponseHeadersRead);
            if (response.StatusCode == HttpStatusCode.Unauthorized && isFrontPage)
                throw new IOException($"The print server's page at {page} asks for a password, so it could not be read.");
            if (!response.IsSuccessStatusCode) return null;

            using Stream body = response.Content.ReadAsStream();
            byte[] buffer = new byte[LargestPageBytes];
            int length = 0;
            for (int read; length < buffer.Length && (read = body.Read(buffer, length, buffer.Length - length)) > 0;) length += read;
            return Encoding.Latin1.GetString(buffer, 0, length);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException && !isFrontPage)
        {
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            // The system's own wording for a failed connection is no help to the person reading it.
            throw new IOException($"Could not open the print server's page at {page}. Nothing answered there. " +
                                  "Check that the print server is switched on and that the address is right.");
        }
    }

    /// <summary>The pages a page points at: links and frames, on the same machine only.</summary>
    private static IEnumerable<Uri> LinksIn(string text, Uri page)
    {
        foreach (Match match in LinkShape().Matches(text))
        {
            string target = match.Groups["to"].Value.Trim();
            if (target.Length == 0 || target.StartsWith('#') || target.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Uri.TryCreate(page, target, out Uri? link)) continue;
            if (link.Scheme != Uri.UriSchemeHttp || !link.Host.Equals(page.Host, StringComparison.OrdinalIgnoreCase)) continue;
            if (PictureOrStyle().IsMatch(link.AbsolutePath)) continue;
            yield return new UriBuilder(link) { Fragment = "" }.Uri;
        }
    }

    [GeneratedRegex(@"\bPS-[0-9A-Za-z]{6}-P[0-9]\b")]
    private static partial Regex QueueNameShape();

    [GeneratedRegex(@"(?:href|src)\s*=\s*[""']?(?<to>[^""'\s>]+)", RegexOptions.IgnoreCase)]
    private static partial Regex LinkShape();

    [GeneratedRegex(@"\.(gif|jpe?g|png|ico|bmp|css)$", RegexOptions.IgnoreCase)]
    private static partial Regex PictureOrStyle();
}
