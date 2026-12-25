using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProgramX.Api.Osm;
using ProgramX.Api.Scouts;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ScoutsSectionFilesTests
{
    private const string Manifest = """
        {"status":true,"data":{"manifest":{"/Guide.pdf":{"upload_id":42,"path":"/Guide.pdf","name":"Guide.pdf","bytes":3,"uploader_id":"private"}}}}
        """;

    [Test]
    public async Task ListsOnlyPublicMetadataAndDownloadsFromConfiguredManifest()
    {
        var actions = new List<string>();
        var client = CreateClient(request =>
        {
            Assert.That(request.RequestUri!.Host, Is.EqualTo("www.onlinescoutmanager.co.uk"));
            Assert.That(request.RequestUri.AbsolutePath, Is.EqualTo("/ext/mymember/attachments/"));
            Assert.That(request.Headers.Authorization!.ToString(), Is.EqualTo("Bearer synthetic-token"));
            var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            Assert.That(query["id"].ToString(), Is.EqualTo("section"));
            Assert.That(query["section_id"].ToString(), Is.EqualTo("123"));
            actions.Add(query["action"].ToString());
            if (query["action"] == "manifest")
            {
                Assert.That(query["path_b64"].ToString(), Is.EqualTo("Lw"));
                return Json(Manifest);
            }
            Assert.That(query["file_b64"].ToString(), Is.EqualTo(Convert.ToBase64String(Encoding.UTF8.GetBytes("/Guide.pdf"))));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
        });

        var files = await client.GetFilesAsync(CancellationToken.None);
        Assert.That(files, Is.EqualTo(new[] { new ScoutsSectionFile("42", "Guide.pdf", 3) }));
        var download = await client.GetFileAsync("42", CancellationToken.None);
        Assert.That(download!.Name, Is.EqualTo("Guide.pdf"));
        Assert.That(download.Content, Is.EqualTo(new byte[] { 1, 2, 3 }));
        Assert.That(await client.GetFileAsync("43", CancellationToken.None), Is.Null);
        Assert.That(await client.GetFileAsync("../42", CancellationToken.None), Is.Null);
        Assert.That(actions, Is.EqualTo(new[] { "manifest", "manifest", "get", "manifest" }));
    }

    [TestCase("""{"status":false,"data":[]}""")]
    [TestCase("""{"status":true,"data":{"manifest":{"/a":{"upload_id":42,"path":"/../a","name":"a","bytes":1}}}}""")]
    [TestCase("""{"status":true,"data":{"manifest":{"/a":{"upload_id":42,"path":"/a","name":"a","bytes":1},"/b":{"upload_id":42,"path":"/b","name":"b","bytes":1}}}}""")]
    public async Task RejectsDeniedOrInvalidManifests(string manifest)
    {
        var client = CreateClient(_ => Json(manifest));
        var error = await Assert.ThrowsAsync<OsmTokenException>(() => client.GetFilesAsync(CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(502));
    }

    [Test]
    public async Task SupportsEmptyManifestAndRejectsMismatchedDownload()
    {
        var empty = CreateClient(_ => Json("""{"status":true,"data":{"manifest":[]}}"""));
        Assert.That(await empty.GetFilesAsync(CancellationToken.None), Is.Empty);
        var client = CreateClient(request => QueryHelpers.ParseQuery(request.RequestUri!.Query)["action"] == "manifest"
            ? Json(Manifest)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2]) });
        var error = await Assert.ThrowsAsync<OsmTokenException>(() => client.GetFileAsync("42", CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(502));
    }

    [Test]
    public async Task RejectsUpstreamJsonErrorEvenWhenItsLengthMatches()
    {
        const string failure = """{"status":false}""";
        var client = CreateClient(request => QueryHelpers.ParseQuery(request.RequestUri!.Query)["action"] == "manifest"
            ? Json(Manifest.Replace("\"bytes\":3", $"\"bytes\":{Encoding.UTF8.GetByteCount(failure)}"))
            : Json(failure));
        var error = await Assert.ThrowsAsync<OsmTokenException>(() => client.GetFileAsync("42", CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(502));
    }

    [Test]
    public async Task RelaysUpstreamRateLimitAndRejectsOversizedManifest()
    {
        var limited = CreateClient(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
            return response;
        });
        var error = await Assert.ThrowsAsync<OsmTokenException>(() => limited.GetFilesAsync(CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(429));
        Assert.That(error.RetryAfter, Is.EqualTo("30"));
        var oversized = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(new byte[2 * 1024 * 1024 + 1])
        });
        error = await Assert.ThrowsAsync<OsmTokenException>(() => oversized.GetFilesAsync(CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(502));
    }

    [Test]
    public async Task RejectsFileOverDownloadLimitBeforeRequestingContent()
    {
        var count = 0;
        var client = CreateClient(_ => { count++; return Json(Manifest.Replace("\"bytes\":3", "\"bytes\":26214401")); });
        var error = await Assert.ThrowsAsync<OsmTokenException>(() => client.GetFileAsync("42", CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(413));
        Assert.That(count, Is.EqualTo(1));
    }

    [Test]
    public async Task ControllerReturnsAttachmentWithNoStoreAndNoSniff()
    {
        var files = Substitute.For<IOsmSectionFilesClient>();
        files.GetFileAsync("42", Arg.Any<CancellationToken>()).Returns(new ScoutsSectionDownload("Guide.pdf", [1, 2, 3]));
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), Substitute.For<IOsmUpcomingClient>(),
            Substitute.For<IScoutsPostsClient>(), files)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var result = (FileContentResult)await controller.GetFile("42", CancellationToken.None);
        Assert.That(result.FileDownloadName, Is.EqualTo("Guide.pdf"));
        Assert.That(result.ContentType, Is.EqualTo("application/octet-stream"));
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));
        Assert.That(controller.Response.Headers.XContentTypeOptions.ToString(), Is.EqualTo("nosniff"));
    }

    private static OsmSectionFilesClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        return new OsmSectionFilesClient(new HttpClient(new StubHandler(respond)), tokens, config, NullLogger<OsmSectionFilesClient>.Instance);
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
