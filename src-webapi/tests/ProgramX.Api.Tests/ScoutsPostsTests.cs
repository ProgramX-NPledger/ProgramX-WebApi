using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProgramX.Api.Scouts;
using ProgramX.Contract;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ScoutsPostsTests
{
    [Test]
    public async Task CombinesSourcesSortsAndLimitsItems()
    {
        var items = string.Concat(Enumerable.Range(1, 11).Select(i =>
            $"<item><title>Post {i}</title><link>https://1stmarown.manxscouts.org.uk/{i}</link><pubDate>{i:D2} Jan 2026 10:00:00 GMT</pubDate></item>"));
        var handler = new StubHandler(uri => uri.Host switch
        {
            "1stmarown.manxscouts.org.uk" => Ok($"<rss><channel>{items}</channel></rss>"),
            "feeds.bbci.co.uk" when uri.AbsolutePath == "/news/topics/cjx6ypzym3rt/rss.xml" =>
                Ok("""<rss><channel><item><title><![CDATA[BBC story]]></title><link>https://www.bbc.co.uk/news/articles/example?at_medium=RSS&amp;at_campaign=rss</link><pubDate>Sun, 01 Feb 2026 10:00:00 GMT</pubDate></item></channel></rss>"""),
            "www.britishscoutingoverseas.org.uk" when uri.AbsolutePath == "/feed/rss2" =>
                Ok("""<rss><channel><item><title><![CDATA[Overseas news]]></title><link>https://www.britishscoutingoverseas.org.uk/news/example</link><pubDate>Sun, 01 Mar 2026 10:00:00 GMT</pubDate></item></channel></rss>"""),
            "www.youtube.com" when uri.AbsolutePath == "/feeds/videos.xml" &&
                QueryHelpers.ParseQuery(uri.Query)["channel_id"] == "UCovJo6xMBhr7jkTmkFSTYzA" =>
                Ok("""<feed xmlns="http://www.w3.org/2005/Atom"><entry><title>Scout video</title><link rel="alternate" href="https://www.youtube.com/watch?v=example"/><published>2026-04-01T10:00:00+00:00</published></entry></feed>"""),
            _ => throw new AssertionException("Unexpected source")
        });
        var client = CreateClient(handler);

        var outcome = await client.GetRecentAsync(CancellationToken.None);
        var result = outcome.Response;

        Assert.That(outcome.AllSourcesUnavailable, Is.False);
        Assert.That(result.UnavailableSources, Is.Empty);
        Assert.That(result.Items, Has.Count.EqualTo(10));
        Assert.That(result.Items[0].Title, Is.EqualTo("Scout video"));
        Assert.That(result.Items[0].Source, Is.EqualTo("Scouts UK YouTube"));
        Assert.That(result.Items[0].Url, Is.EqualTo("https://www.youtube.com/watch?v=example"));
        Assert.That(result.Items[0].DateKind, Is.EqualTo("published"));
        Assert.That(result.Items[1].Source, Is.EqualTo("British Scouting Overseas"));
        Assert.That(result.Items[1].Url, Is.EqualTo("https://www.britishscoutingoverseas.org.uk/news/example"));
        Assert.That(result.Items[2].Source, Is.EqualTo("BBC News"));
        Assert.That(result.Items[2].Url, Is.EqualTo("https://www.bbc.co.uk/news/articles/example?at_medium=RSS&at_campaign=rss"));
        Assert.That(result.Items.Select(x => x.Published), Is.Ordered.Descending);
        Assert.That(result.Items[^1].Title, Is.EqualTo("Post 5"));
        await client.GetRecentAsync(CancellationToken.None);
        Assert.That(handler.Count, Is.EqualTo(4));
        Assert.That(handler.OverseasUserAgent, Is.EqualTo("ProgramX/1.0"));
    }

    [Test]
    public async Task ReportsUnavailableSourcesAndKeepsAvailablePosts()
    {
        var handler = new StubHandler(uri => uri.Host switch
        {
            "1stmarown.manxscouts.org.uk" => Ok("""<rss><channel><item><title>Post</title><link>https://1stmarown.manxscouts.org.uk/post</link><pubDate>01 Jan 2026 10:00:00 GMT</pubDate></item></channel></rss>"""),
            "feeds.bbci.co.uk" => new HttpResponseMessage(HttpStatusCode.Forbidden),
            _ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        });

        var result = (await CreateClient(handler).GetRecentAsync(CancellationToken.None)).Response;

        Assert.That(result.Items.Select(x => x.Title), Is.EqualTo(new[] { "Post" }));
        Assert.That(result.UnavailableSources, Is.EqualTo(new[] { "BBC News", "British Scouting Overseas", "Scouts UK YouTube" }));
    }

    [Test]
    public async Task RejectsUnsafeLinksAndDtds()
    {
        var handler = new StubHandler(uri => uri.Host switch
        {
            "1stmarown.manxscouts.org.uk" => Ok("""<!DOCTYPE rss [<!ENTITY x "test">]><rss><channel/></rss>"""),
            "feeds.bbci.co.uk" => Ok("""<rss><channel><item><title>Unsafe</title><link>https://evil.example/</link><pubDate>Sun, 01 Feb 2026 10:00:00 GMT</pubDate></item></channel></rss>"""),
            "www.youtube.com" => Ok("""<feed xmlns="http://www.w3.org/2005/Atom"><entry><title>Unsafe</title><link rel="alternate" href="https://evil.example/watch"/><published>2026-04-01T10:00:00Z</published></entry></feed>"""),
            _ => Ok("""<rss><channel><item><title>Unsafe</title><link>javascript:alert(1)</link><pubDate>Sun, 01 Mar 2026 10:00:00 GMT</pubDate></item></channel></rss>""")
        });

        var outcome = await CreateClient(handler).GetRecentAsync(CancellationToken.None);
        var result = outcome.Response;

        Assert.That(result.Items, Is.Empty);
        Assert.That(result.UnavailableSources, Has.Count.EqualTo(4));
        Assert.That(outcome.AllSourcesUnavailable, Is.True);
    }

    [Test]
    public async Task ReturnsAvailableWhenOnlyYouTubeRespondsWithNoEntries()
    {
        var handler = new StubHandler(uri => uri.Host == "www.youtube.com"
            ? Ok("""<feed xmlns="http://www.w3.org/2005/Atom"></feed>""")
            : new HttpResponseMessage(HttpStatusCode.Forbidden));
        var outcome = await CreateClient(handler).GetRecentAsync(CancellationToken.None);
        Assert.That(outcome.AllSourcesUnavailable, Is.False);
        Assert.That(outcome.Response.Items, Is.Empty);
        Assert.That(outcome.Response.UnavailableSources, Has.Count.EqualTo(3));
        var posts = Substitute.For<IScoutsPostsClient>();
        posts.GetRecentAsync(Arg.Any<CancellationToken>()).Returns(outcome);
        var controller = CreateController(posts);
        Assert.That(await controller.GetRss(CancellationToken.None), Is.TypeOf<OkObjectResult>());
    }

    [Test]
    public async Task ReturnsUnavailableWhenEverySourceFails()
    {
        var posts = Substitute.For<IScoutsPostsClient>();
        posts.GetRecentAsync(Arg.Any<CancellationToken>()).Returns(new ScoutsPostsResult(new ScoutsRssResponse([], ["A", "B", "C", "D"]), true));
        var controller = CreateController(posts);

        var response = (ObjectResult)await controller.GetRss(CancellationToken.None);

        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status503ServiceUnavailable));
    }

    private static ScoutsController CreateController(IScoutsPostsClient posts) =>
        new(Substitute.For<IScoutsOsmClient>(), Substitute.For<IOsmUpcomingClient>(), posts,
            Substitute.For<IOsmSectionFilesClient>(), Microsoft.Extensions.Logging.Abstractions.NullLogger<ScoutsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

    private static ScoutsPostsClient CreateClient(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("scouts-posts").Returns(new HttpClient(handler));
        return new ScoutsPostsClient(factory, NullLogger<ScoutsPostsClient>.Instance);
    }

    private static HttpResponseMessage Ok(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "text/plain")
    };

    private sealed class StubHandler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Count => count;
        public string? OverseasUserAgent { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref count);
            if (request.RequestUri!.Host == "www.britishscoutingoverseas.org.uk")
                OverseasUserAgent = request.Headers.UserAgent.ToString();
            return Task.FromResult(respond(request.RequestUri!));
        }

        private int count;
    }
}
