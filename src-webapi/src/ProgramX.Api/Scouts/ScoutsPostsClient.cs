using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using ProgramX.Contract;

namespace ProgramX.Api.Scouts;

public interface IScoutsPostsClient
{
    Task<ScoutsPostsResult> GetRecentAsync(CancellationToken cancellationToken);
}

public sealed record ScoutsPostsResult(ScoutsRssResponse Response, bool AllSourcesUnavailable);

public sealed class ScoutsPostsClient(IHttpClientFactory clients, ILogger<ScoutsPostsClient> logger) : IScoutsPostsClient
{
    private const string Marown = "1st Marown Scouts";
    private const string Bbc = "BBC News";
    private const string Overseas = "British Scouting Overseas";
    private const string YouTube = "Scouts UK YouTube";
    private const string MarownUrl = "https://1stmarown.manxscouts.org.uk/feed/";
    private const string BbcUrl = "https://feeds.bbci.co.uk/news/topics/cjx6ypzym3rt/rss.xml";
    private const string OverseasUrl = "https://www.britishscoutingoverseas.org.uk/feed/rss2";
    private const string YouTubeUrl = "https://www.youtube.com/feeds/videos.xml?channel_id=UCovJo6xMBhr7jkTmkFSTYzA";
    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";
    private readonly SemaphoreSlim gate = new(1, 1);
    private ScoutsPostsResult? cached;
    private DateTimeOffset cacheUntil;

    public async Task<ScoutsPostsResult> GetRecentAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (cached is not null && cacheUntil > DateTimeOffset.UtcNow)
                return cached;

            var client = clients.CreateClient("scouts-posts");
            var sources = await Task.WhenAll(
                LoadAsync(Marown, () => LoadRssAsync(client, MarownUrl, Marown, ["1stmarown.manxscouts.org.uk"], cancellationToken), cancellationToken),
                LoadAsync(Bbc, () => LoadRssAsync(client, BbcUrl, Bbc, ["www.bbc.co.uk", "bbc.co.uk", "www.bbc.com", "bbc.com"], cancellationToken), cancellationToken),
                LoadAsync(Overseas, () => LoadRssAsync(client, OverseasUrl, Overseas, ["www.britishscoutingoverseas.org.uk"], cancellationToken), cancellationToken),
                LoadAsync(YouTube, () => LoadYouTubeAsync(client, cancellationToken), cancellationToken));
            var response = new ScoutsRssResponse(
                sources.Where(x => x.Items is not null).SelectMany(x => x.Items!)
                    .OrderByDescending(x => x.Published)
                    .ThenBy(x => x.Source, StringComparer.Ordinal)
                    .ThenBy(x => x.Title, StringComparer.Ordinal)
                    .Take(10).ToArray(),
                sources.Where(x => x.Items is null).Select(x => x.Name).ToArray());
            var result = new ScoutsPostsResult(response, sources.All(x => x.Items is null));
            if (!result.AllSourcesUnavailable)
            {
                cached = result;
                cacheUntil = DateTimeOffset.UtcNow.AddMinutes(2);
            }
            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<(string Name, IReadOnlyList<ScoutsRssPostDto>? Items)> LoadAsync(
        string source, Func<Task<IReadOnlyList<ScoutsRssPostDto>>> load, CancellationToken cancellationToken)
    {
        try
        {
            return (source, await load());
        }
        catch (Exception exception) when (exception is HttpRequestException or XmlException or InvalidDataException ||
                                           exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Recent posts source {Source} unavailable ({Reason}; upstream status {StatusCode}).",
                source, exception.GetType().Name, (exception as HttpRequestException)?.StatusCode);
            return (source, null);
        }
    }

    private static async Task<IReadOnlyList<ScoutsRssPostDto>> LoadRssAsync(HttpClient client, string url, string source,
        string[] allowedHosts, CancellationToken cancellationToken)
    {
        var document = await LoadFeedAsync(client, url, source == Overseas, cancellationToken);
        var channel = document.Root?.Element("channel") ?? throw new InvalidDataException("RSS channel missing.");
        var posts = new List<ScoutsRssPostDto>();
        foreach (var item in channel.Elements("item"))
        {
            var title = ValidTitle((string?)item.Element("title"));
            var link = ValidLink((string?)item.Element("link"), allowedHosts);
            if (!DateTimeOffset.TryParse((string?)item.Element("pubDate"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal, out var published))
                throw new InvalidDataException("Invalid RSS date.");
            posts.Add(new ScoutsRssPostDto(source, title, published, link, "published"));
        }
        return posts;
    }

    private static async Task<IReadOnlyList<ScoutsRssPostDto>> LoadYouTubeAsync(HttpClient client, CancellationToken cancellationToken)
    {
        var document = await LoadFeedAsync(client, YouTubeUrl, false, cancellationToken);
        if (document.Root?.Name != Atom + "feed")
            throw new InvalidDataException("Atom feed missing.");
        var posts = new List<ScoutsRssPostDto>();
        foreach (var entry in document.Root.Elements(Atom + "entry"))
        {
            var title = ValidTitle((string?)entry.Element(Atom + "title"));
            var link = entry.Elements(Atom + "link").FirstOrDefault(x => (string?)x.Attribute("rel") == "alternate");
            var url = ValidLink((string?)link?.Attribute("href"), "www.youtube.com", "youtube.com");
            if (!DateTimeOffset.TryParse((string?)entry.Element(Atom + "published"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal, out var published))
                throw new InvalidDataException("Invalid Atom date.");
            posts.Add(new ScoutsRssPostDto(YouTube, title, published, url, "published"));
        }
        return posts;
    }

    private static async Task<XDocument> LoadFeedAsync(HttpClient client, string url, bool identifyClient, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (identifyClient)
            request.Headers.UserAgent.ParseAdd("ProgramX/1.0");
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var xml = await response.Content.ReadAsStringAsync(cancellationToken);
        using var input = new StringReader(xml);
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 4 * 1024 * 1024
        });
        return XDocument.Load(reader);
    }

    private static string ValidTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 300 || title.Any(char.IsControl))
            throw new InvalidDataException("Invalid post title.");
        return title.Trim();
    }

    private static string ValidLink(string? link, params string[] allowedHosts)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo) || !allowedHosts.Contains(uri.IdnHost, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid post URL.");
        return uri.ToString();
    }
}
