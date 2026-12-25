using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
            _ => Ok("""<script type="application/ld+json">{"@type":"NewsArticle","headline":"National news","datePublished":"2026-03-01T10:00:00Z","url":"https://www.scouts.org.uk/news/article"}</script>""")
        });
        var client = CreateClient(handler);

        var result = await client.GetRecentAsync(CancellationToken.None);

        Assert.That(result.UnavailableSources, Is.Empty);
        Assert.That(result.Items, Has.Count.EqualTo(10));
        Assert.That(result.Items[0].Title, Is.EqualTo("National news"));
        Assert.That(result.Items[1].Title, Is.EqualTo("BBC story"));
        Assert.That(result.Items[1].Source, Is.EqualTo("BBC News"));
        Assert.That(result.Items[1].DateKind, Is.EqualTo("published"));
        Assert.That(result.Items[1].Url, Is.EqualTo("https://www.bbc.co.uk/news/articles/example?at_medium=RSS&at_campaign=rss"));
        Assert.That(result.Items.Select(x => x.Published), Is.Ordered.Descending);
        Assert.That(result.Items[^1].Title, Is.EqualTo("Post 4"));
        await client.GetRecentAsync(CancellationToken.None);
        Assert.That(handler.Count, Is.EqualTo(3));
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

        var result = await CreateClient(handler).GetRecentAsync(CancellationToken.None);

        Assert.That(result.Items.Select(x => x.Title), Is.EqualTo(new[] { "Post" }));
        Assert.That(result.UnavailableSources, Is.EqualTo(new[] { "BBC News", "The Scouts Association" }));
    }

    [Test]
    public async Task RejectsUnsafeLinksAndDtds()
    {
        var handler = new StubHandler(uri => uri.Host switch
        {
            "1stmarown.manxscouts.org.uk" => Ok("""<!DOCTYPE rss [<!ENTITY x "test">]><rss><channel/></rss>"""),
            "feeds.bbci.co.uk" => Ok("""<rss><channel><item><title>Unsafe</title><link>https://evil.example/</link><pubDate>Sun, 01 Feb 2026 10:00:00 GMT</pubDate></item></channel></rss>"""),
            _ => Ok("""<script type="application/ld+json">{"@type":"NewsArticle","headline":"News","datePublished":"2026-03-01","url":"javascript:alert(1)"}</script>""")
        });

        var result = await CreateClient(handler).GetRecentAsync(CancellationToken.None);

        Assert.That(result.Items, Is.Empty);
        Assert.That(result.UnavailableSources, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task ReturnsUnavailableWhenEverySourceFails()
    {
        var posts = Substitute.For<IScoutsPostsClient>();
        posts.GetRecentAsync(Arg.Any<CancellationToken>()).Returns(new ScoutsRssResponse([], ["A", "B", "C"]));
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), Substitute.For<IOsmUpcomingClient>(), posts,
            Substitute.For<IOsmSectionFilesClient>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var response = (ObjectResult)await controller.GetRss(CancellationToken.None);

        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status503ServiceUnavailable));
    }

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

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref count);
            return Task.FromResult(respond(request.RequestUri!));
        }

        private int count;
    }
}
