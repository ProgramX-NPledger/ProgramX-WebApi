using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ProgramX.Platform.Feeds;

/// <summary>
/// Reads recent posts from the configured sites. Only configured page URLs (and an RSS URL on the same host) are ever
/// requested, so callers cannot make the API fetch arbitrary URLs. Nothing is cached or persisted.
/// </summary>
public sealed partial class FeedService : IFeedService
{
    public const string HttpClientName = "feeds";

    private readonly IHttpClientFactory _httpClients;
    private readonly FeedsOptions _options;
    private readonly ILogger<FeedService> _logger;

    public FeedService(IHttpClientFactory httpClients, IOptions<FeedsOptions> options, ILogger<FeedService> logger)
    {
        _httpClients = httpClients;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<FeedResult> GetLatestAsync(CancellationToken cancellationToken)
    {
        var tasks = _options.Sources.Select(source => ReadSourceAsync(source, cancellationToken)).ToArray();
        var results = await Task.WhenAll(tasks);

        var items = results.SelectMany(x => x.Items)
            .OrderByDescending(x => x.PublishedAt ?? DateTimeOffset.MinValue)
            .ToList();
        var failed = _options.Sources.Where((_, i) => results[i].Failed).Select(x => x.Name).ToList();
        return new FeedResult(items, failed);
    }

    private async Task<(IReadOnlyList<FeedItem> Items, bool Failed)> ReadSourceAsync(FeedSource source, CancellationToken cancellationToken)
    {
        try
        {
            var pageUri = new Uri(source.PageUrl);
            var feedUri = await DiscoverFeedUriAsync(pageUri, cancellationToken);
            if (feedUri is null)
            {
                FeedLog.Failed(_logger, source.Name, "no_feed");
                return ([], true);
            }

            var xml = await DownloadAsync(feedUri, cancellationToken);
            return (Parse(xml, source, _options.MaxItemsPerSource), false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or XmlException or OperationCanceledException or UriFormatException or InvalidDataException)
        {
            // Exception text can contain URLs, so only the exception type is recorded.
            FeedLog.Failed(_logger, source.Name, ex.GetType().Name);
            return ([], true);
        }
    }

    internal async Task<Uri?> DiscoverFeedUriAsync(Uri pageUri, CancellationToken cancellationToken)
    {
        var html = await DownloadAsync(pageUri, cancellationToken);
        foreach (Match link in LinkTag().Matches(html))
        {
            var tag = link.Value;
            if (!AlternateRel().IsMatch(tag) || !FeedType().IsMatch(tag))
            {
                continue;
            }
            var href = Href().Match(tag);
            if (href.Success
                && Uri.TryCreate(pageUri, WebUtility.HtmlDecode(href.Groups[1].Value), out var candidate)
                && candidate.Scheme == Uri.UriSchemeHttps
                && string.Equals(candidate.Host, pageUri.Host, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }
        return null;
    }

    private async Task<string> DownloadAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidDataException();
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.RequestTimeoutSeconds)));
        var client = _httpClients.CreateClient(HttpClientName);
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > _options.MaxResponseBytes)
        {
            throw new InvalidDataException();
        }

        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, timeout.Token)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > _options.MaxResponseBytes)
            {
                throw new InvalidDataException();
            }
        }
        return System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    internal static IReadOnlyList<FeedItem> Parse(string xml, FeedSource source, int maxItems)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(xml), settings);
        var document = XDocument.Load(reader);
        var items = new List<FeedItem>();

        foreach (var element in document.Descendants().Where(x => x.Name.LocalName is "item" or "entry"))
        {
            var title = PlainText(ChildValue(element, "title"), 300);
            var url = element.Name.LocalName == "entry" ? AtomLink(element) : ChildValue(element, "link");
            if (title is null || !Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var link)
                || link.Scheme is not ("http" or "https"))
            {
                continue;
            }

            var published = ChildValue(element, "pubDate") ?? ChildValue(element, "published") ?? ChildValue(element, "updated") ?? ChildValue(element, "date");
            var summary = PlainText(ChildValue(element, "description") ?? ChildValue(element, "summary") ?? ChildValue(element, "content"), 600);
            items.Add(new FeedItem(
                title,
                link.ToString(),
                DateTimeOffset.TryParse(published, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var date) ? date : null,
                summary,
                source.Pill,
                source.PillColour));
        }

        return items.OrderByDescending(x => x.PublishedAt ?? DateTimeOffset.MinValue).Take(Math.Max(1, maxItems)).ToList();
    }

    private static string? ChildValue(XElement element, string localName) =>
        element.Elements().FirstOrDefault(x => x.Name.LocalName == localName)?.Value;

    private static string? AtomLink(XElement entry)
    {
        var links = entry.Elements().Where(x => x.Name.LocalName == "link").ToList();
        var alternate = links.FirstOrDefault(x => (string?)x.Attribute("rel") is null or "alternate") ?? links.FirstOrDefault();
        return (string?)alternate?.Attribute("href");
    }

    internal static string? PlainText(string? html, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }
        var text = WebUtility.HtmlDecode(Tag().Replace(html, " "));
        text = Whitespace().Replace(text, " ").Trim();
        if (text.Length == 0)
        {
            return null;
        }
        return text.Length > maxLength ? text[..maxLength].TrimEnd() + "…" : text;
    }

    [GeneratedRegex("<link\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex LinkTag();

    [GeneratedRegex("rel\\s*=\\s*[\"']alternate[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex AlternateRel();

    [GeneratedRegex("type\\s*=\\s*[\"']application/(rss|atom)\\+xml[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex FeedType();

    [GeneratedRegex("href\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex Href();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();

    [GeneratedRegex("\\s+")]
    private static partial Regex Whitespace();
}

internal static partial class FeedLog
{
    [LoggerMessage(EventId = 3001, Level = LogLevel.Warning, Message = "Feed source {Source} unavailable: {Category}")]
    public static partial void Failed(ILogger logger, string source, string category);
}
