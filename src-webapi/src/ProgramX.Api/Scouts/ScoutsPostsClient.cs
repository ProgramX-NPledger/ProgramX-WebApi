using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using ProgramX.Contract;

namespace ProgramX.Api.Scouts;

public interface IScoutsPostsClient
{
    Task<ScoutsRssResponse> GetRecentAsync(CancellationToken cancellationToken);
}

public sealed class ScoutsPostsClient(IHttpClientFactory clients, ILogger<ScoutsPostsClient> logger) : IScoutsPostsClient
{
    private const string Marown = "1st Marown Scouts";
    private const string Manx = "Manx Scouts";
    private const string Association = "The Scouts Association";
    private const string ManxUrl = "https://scouts.im/events";
    private const string AssociationUrl = "https://www.scouts.org.uk/news";
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private readonly SemaphoreSlim gate = new(1, 1);
    private ScoutsRssResponse? cached;
    private DateTimeOffset cacheUntil;

    public async Task<ScoutsRssResponse> GetRecentAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (cached is not null && cacheUntil > DateTimeOffset.UtcNow)
                return cached;

            var client = clients.CreateClient("scouts-posts");
            var sources = await Task.WhenAll(
                LoadAsync(Marown, () => LoadMarownAsync(client, cancellationToken), cancellationToken),
                LoadAsync(Manx, () => LoadManxAsync(client, cancellationToken), cancellationToken),
                LoadAsync(Association, () => LoadAssociationAsync(client, cancellationToken), cancellationToken));
            var result = new ScoutsRssResponse(
                sources.Where(x => x.Items is not null).SelectMany(x => x.Items!)
                    .OrderByDescending(x => x.Published)
                    .ThenBy(x => x.Source, StringComparer.Ordinal)
                    .ThenBy(x => x.Title, StringComparer.Ordinal)
                    .Take(10).ToArray(),
                sources.Where(x => x.Items is null).Select(x => x.Name).ToArray());
            if (result.UnavailableSources.Count < sources.Length)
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
        catch (Exception exception) when (exception is HttpRequestException or XmlException or JsonException or
                                           InvalidDataException or RegexMatchTimeoutException ||
                                           exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Recent posts source {Source} unavailable ({Reason}; upstream status {StatusCode}).",
                source, exception.GetType().Name, (exception as HttpRequestException)?.StatusCode);
            return (source, null);
        }
    }

    private static async Task<IReadOnlyList<ScoutsRssPostDto>> LoadMarownAsync(HttpClient client, CancellationToken cancellationToken)
    {
        var xml = await client.GetStringAsync("https://1stmarown.manxscouts.org.uk/feed/", cancellationToken);
        using var input = new StringReader(xml);
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 4 * 1024 * 1024
        });
        var document = XDocument.Load(reader);
        var channel = document.Root?.Element("channel") ?? throw new InvalidDataException("RSS channel missing.");
        var posts = new List<ScoutsRssPostDto>();
        foreach (var item in channel.Elements("item"))
        {
            var title = ValidTitle((string?)item.Element("title"));
            var link = ValidLink((string?)item.Element("link"), "1stmarown.manxscouts.org.uk");
            if (!DateTimeOffset.TryParse((string?)item.Element("pubDate"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal, out var published))
                throw new InvalidDataException("Invalid RSS date.");
            posts.Add(new ScoutsRssPostDto(Marown, title, published, link, "published"));
        }
        return posts;
    }

    private static async Task<IReadOnlyList<ScoutsRssPostDto>> LoadManxAsync(HttpClient client, CancellationToken cancellationToken)
    {
        var html = await client.GetStringAsync(ManxUrl, cancellationToken);
        var asset = Regex.Match(html, """\bsrc\s*=\s*["'](?<path>/assets/index-[A-Za-z0-9_-]+\.js)["']""",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        if (!asset.Success)
            throw new InvalidDataException("Manx event script not found.");
        var script = await client.GetStringAsync(new Uri(new Uri(ManxUrl), asset.Groups["path"].Value), cancellationToken);
        var matches = Regex.Matches(script,
            """title:"(?<title>(?:\\.|[^"\\])*)",date:"(?:\\.|[^"\\])*",isoDate:"(?<date>\d{4}-\d{2}-\d{2})\x22""",
            RegexOptions.CultureInvariant, RegexTimeout);
        if (matches.Count == 0)
            throw new InvalidDataException("Manx event data not found.");
        var posts = new List<ScoutsRssPostDto>();
        foreach (Match match in matches)
        {
            var title = ValidTitle(JsonSerializer.Deserialize<string>($"\"{match.Groups["title"].Value}\""));
            if (!DateOnly.TryParseExact(match.Groups["date"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date))
                throw new InvalidDataException("Invalid Manx event date.");
            posts.Add(new ScoutsRssPostDto(Manx, title, new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                ManxUrl, "event"));
        }
        return posts;
    }

    private static async Task<IReadOnlyList<ScoutsRssPostDto>> LoadAssociationAsync(HttpClient client, CancellationToken cancellationToken)
    {
        var html = await client.GetStringAsync(AssociationUrl, cancellationToken);
        var scripts = Regex.Matches(html,
            """<script\b(?=[^>]*\btype\s*=\s*["']application/ld\+json["'])[^>]*>(?<json>.*?)</script\s*>""",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant, RegexTimeout);
        var posts = new List<ScoutsRssPostDto>();
        foreach (Match script in scripts)
        {
            using var document = JsonDocument.Parse(script.Groups["json"].Value);
            AddArticles(document.RootElement, posts);
        }
        if (posts.Count == 0)
            throw new InvalidDataException("Scouts news articles not found.");
        return posts;
    }

    private static void AddArticles(JsonElement element, List<ScoutsRssPostDto> posts)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
                AddArticles(child, posts);
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("@type", out var type) && type.ValueKind == JsonValueKind.String &&
                type.GetString() is "NewsArticle" or "Article" or "BlogPosting")
            {
                var title = ValidTitle(StringProperty(element, "headline") ?? StringProperty(element, "name"));
                var link = ValidLink(StringProperty(element, "url") ?? StringProperty(element, "@id"), "www.scouts.org.uk", "scouts.org.uk");
                if (!DateTimeOffset.TryParse(StringProperty(element, "datePublished"), CultureInfo.InvariantCulture,
                        DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal, out var published))
                    throw new InvalidDataException("Invalid Scouts news date.");
                posts.Add(new ScoutsRssPostDto(Association, title, published, link, "published"));
            }
            foreach (var property in element.EnumerateObject())
                if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    AddArticles(property.Value, posts);
        }
    }

    private static string? StringProperty(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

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
