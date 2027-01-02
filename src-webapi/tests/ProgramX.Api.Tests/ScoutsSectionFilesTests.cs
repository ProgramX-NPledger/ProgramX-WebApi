using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using ProgramX.Api.Osm;
using ProgramX.Api.Scouts;
using ProgramX.Contract;
using ProgramX.Data;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class ScoutsSectionFilesTests
{
    private const string Manifest = """
        {"status":true,"data":{"manifest":{"/Guide.pdf":{"upload_id":42,"path":"/Guide.pdf","name":"Guide.pdf","bytes":3,"uploader_id":"private"}}}}
        """;

    [Test]
    public async Task DashboardExtraFailureReturnsTheRequestCorrelationId()
    {
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.GetDashboardExtraAsync("meeting", "10", "description", Arg.Any<CancellationToken>())
            .Returns<Task<UpcomingActivityExtra?>>(_ => throw new OsmTokenException(StatusCodes.Status502BadGateway));
        var logger = Substitute.For<ILogger<ScoutsController>>();
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), upcoming,
            Substitute.For<IScoutsPostsClient>(), Substitute.For<IOsmSectionFilesClient>(), logger)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var correlation = Guid.NewGuid().ToString();
        controller.Request.Headers["X-Correlation-ID"] = correlation;

        var options = new DbContextOptionsBuilder<ProgramXDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new ProgramXDbContext(options);
        var cache = new OsmCache(db, TimeProvider.System, NullLogger<OsmCache>.Instance);
        var result = (ObjectResult)await controller.GetDashboardExtra("meeting", "10", "description", cache, CancellationToken.None);
        Assert.That(result.StatusCode, Is.EqualTo(502));
        var envelope = (ErrorEnvelope)result.Value!;
        Assert.That(((Dictionary<string, string>)envelope.Error.Details!)["correlationId"], Is.EqualTo(correlation));
    }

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
                Assert.That(query.ContainsKey("path_b64"), Is.False);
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

    [TestCase("""{"status":false,"error":"private detail"}""", "status false")]
    [TestCase("""{"status":true,"data":{"manifest":{"/private":{"upload_id":"42"}}}}""", "invalid upload id")]
    [TestCase("""{"status":true,"data":{"manifest":{"/private":{"upload_id":42,"path":"/../private","name":"private","bytes":1}}}}""", "path or name did not pass validation")]
    public async Task LogsManifestFailureCategoryWithoutResponseData(string manifest, string reason)
    {
        var logger = new RecordingLogger();
        var client = CreateClient(_ => Json(manifest), logger);
        Assert.That((await Assert.ThrowsAsync<OsmTokenException>(() => client.GetFilesAsync(CancellationToken.None)))!.StatusCode,
            Is.EqualTo(502));
        Assert.That(logger.Warnings, Has.Some.Contains(reason));
        Assert.That(string.Join(" ", logger.Warnings), Does.Not.Contain("private"));
    }

    [TestCase("""{"status":false,"error":{"code":"access-error-3","message":"Permission denied for synthetic-secret"}}""", "Object", "access-error-3", "access-related")]
    [TestCase("""{"status":false,"error":"invalid_scope"}""", "String", "invalid_scope", "scope-related")]
    [TestCase("""{"status":false,"error":{"code":"synthetic-secret","message":"synthetic-secret"}}""", "Object", "unrecognized", "unclassified")]
    [TestCase("""{"status":false,"error":"access-error-3 synthetic-secret"}""", "String", "unrecognized", "unclassified")]
    [TestCase("""{"status":false}""", "Missing", "not-provided", "unavailable")]
    public async Task LogsSafeDiagnosticsForRejectedManifests(string manifest, string type, string code, string hint)
    {
        var logger = new RecordingLogger();
        var client = CreateClient(_ => Json(manifest), logger);

        await Assert.ThrowsAsync<OsmTokenException>(() => client.GetFilesAsync(CancellationToken.None));

        var warning = logger.Warnings.Single();
        Assert.That(warning, Does.Contain("Operation: section_files"));
        Assert.That(warning, Does.Contain($"error type: {type}"));
        Assert.That(warning, Does.Contain($"code: {code}"));
        Assert.That(warning, Does.Contain($"hint: {hint}"));
        Assert.That(warning, Does.Not.Contain("synthetic-secret"));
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
            Substitute.For<IScoutsPostsClient>(), files, NullLogger<ScoutsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var result = (FileContentResult)await controller.GetFile("42", CancellationToken.None);
        Assert.That(result.FileDownloadName, Is.EqualTo("Guide.pdf"));
        Assert.That(result.ContentType, Is.EqualTo("application/octet-stream"));
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));
        Assert.That(controller.Response.Headers.XContentTypeOptions.ToString(), Is.EqualTo("nosniff"));
    }

    [TestCase("meeting", "/ext/programme/", "programme", "evening_id", "programmeAttachmentsManifest", "programmeAttachmentsGet")]
    [TestCase("event", "/ext/events/event/", "public", "event_id", "eventAttachmentsManifest", "eventAttachmentsGet")]
    public async Task ActivityFilesUseSelectedManifestAndRecheckBeforeDownload(
        string type, string path, string mode, string idField, string manifestAction, string getAction)
    {
        var actions = new List<string>();
        var client = CreateClient(request =>
        {
            Assert.That(request.RequestUri!.Host, Is.EqualTo("www.onlinescoutmanager.co.uk"));
            Assert.That(request.RequestUri.AbsolutePath, Is.EqualTo(path));
            Assert.That(request.Headers.Authorization!.ToString(), Is.EqualTo("Bearer synthetic-token"));
            var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
            Assert.That(query["id"].ToString(), Is.EqualTo("20"));
            Assert.That(query[idField].ToString(), Is.EqualTo("20"));
            Assert.That(query["section_id"].ToString(), Is.EqualTo("123"));
            Assert.That(query["upload_mode"].ToString(), Is.EqualTo(mode));
            Assert.That(query["temp"].ToString(), Is.EqualTo("false"));
            actions.Add(query["action"].ToString());
            if (query["action"] == manifestAction)
            {
                Assert.That(query["path_b64"].ToString(), Is.EqualTo("Lw"));
                return Json(Manifest);
            }
            Assert.That(query["action"].ToString(), Is.EqualTo(getAction));
            Assert.That(query["file_b64"].ToString(), Is.EqualTo(WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes("/Guide.pdf"))));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
        });

        Assert.That(await client.GetActivityFilesAsync(type, "20", CancellationToken.None),
            Is.EqualTo(new[] { new ScoutsSectionFile("42", "Guide.pdf", 3) }));
        var download = await client.GetActivityFileAsync(type, "20", "42", CancellationToken.None);
        Assert.That(download!.Content, Is.EqualTo(new byte[] { 1, 2, 3 }));
        Assert.That(await client.GetActivityFileAsync(type, "20", "43", CancellationToken.None), Is.Null);
        Assert.That(actions, Is.EqualTo(new[] { manifestAction, manifestAction, getAction, manifestAction }));
    }

    [Test]
    public async Task AtHomeAvailabilityReturnsOnlyStatusAndRelaysUpstreamFailure()
    {
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.GetUpcomingWithAtHomeAsync(Arg.Any<CancellationToken>()).Returns([
            new UpcomingScoutsActivity("10", "meeting", "Meeting", new DateOnly(2099, 1, 1), null, null, null, null, null, true),
            new UpcomingScoutsActivity("20", "event", "Event", new DateOnly(2099, 1, 2), null, null, null, null, null, null)
        ]);
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), upcoming,
            Substitute.For<IScoutsPostsClient>(), Substitute.For<IOsmSectionFilesClient>(), NullLogger<ScoutsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var response = (OkObjectResult)await controller.GetUpcomingAtHome(CancellationToken.None);
        Assert.That(response.Value, Is.EqualTo(new[] { new UpcomingActivityAtHome("meeting", "10", true), new UpcomingActivityAtHome("event", "20", null) }));
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));

        upcoming.GetUpcomingWithAtHomeAsync(Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<UpcomingScoutsActivity>>>(_ => throw new OsmTokenException(429, "30"));
        var error = (ObjectResult)await controller.GetUpcomingAtHome(CancellationToken.None);
        Assert.That(error.StatusCode, Is.EqualTo(429));
        Assert.That(controller.Response.Headers.RetryAfter.ToString(), Is.EqualTo("30"));
    }

    [Test]
    public async Task UpcomingFileAvailabilityIncludesOnlyActivitiesWithFilesAndRelaysErrors()
    {
        var files = Substitute.For<IOsmSectionFilesClient>();
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.GetUpcomingForFilesAsync(Arg.Any<CancellationToken>()).Returns([
            new UpcomingScoutsActivity("10", "meeting", "Meeting", new DateOnly(2099, 1, 1), null, null, null, null, null),
            new UpcomingScoutsActivity("20", "event", "Event", new DateOnly(2099, 1, 2), null, null, null, null, null)
        ]);
        files.GetActivityFilesAsync("meeting", "10", Arg.Any<CancellationToken>()).Returns([]);
        files.GetActivityFilesAsync("event", "20", Arg.Any<CancellationToken>())
            .Returns([new ScoutsSectionFile("42", "Guide.pdf", 3)]);
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), upcoming,
            Substitute.For<IScoutsPostsClient>(), files, NullLogger<ScoutsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var response = (OkObjectResult)await controller.GetUpcomingActivitiesWithFiles(CancellationToken.None);
        Assert.That(response.Value, Is.EqualTo(new[] { new UpcomingActivityWithFiles("event", "20") }));
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));

        files.GetActivityFilesAsync("event", "20", Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<ScoutsSectionFile>>>(_ => throw new OsmTokenException(429, "30"));
        var error = (ObjectResult)await controller.GetUpcomingActivitiesWithFiles(CancellationToken.None);
        Assert.That(error.StatusCode, Is.EqualTo(429));
        Assert.That(controller.Response.Headers.RetryAfter.ToString(), Is.EqualTo("30"));
    }

    [Test]
    public async Task UpcomingFileAvailabilityDoesNotOverlapFileLookups()
    {
        var files = Substitute.For<IOsmSectionFilesClient>();
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.GetUpcomingForFilesAsync(Arg.Any<CancellationToken>()).Returns([
            new UpcomingScoutsActivity("10", "meeting", "Meeting", new DateOnly(2099, 1, 1), null, null, null, null, null),
            new UpcomingScoutsActivity("20", "event", "Event", new DateOnly(2099, 1, 2), null, null, null, null, null)
        ]);
        var firstLookup = new TaskCompletionSource<IReadOnlyList<ScoutsSectionFile>>(TaskCreationOptions.RunContinuationsAsynchronously);
        files.GetActivityFilesAsync("meeting", "10", Arg.Any<CancellationToken>()).Returns(firstLookup.Task);
        files.GetActivityFilesAsync("event", "20", Arg.Any<CancellationToken>())
            .Returns([new ScoutsSectionFile("42", "Guide.pdf", 3)]);
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), upcoming,
            Substitute.For<IScoutsPostsClient>(), files, NullLogger<ScoutsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var request = controller.GetUpcomingActivitiesWithFiles(CancellationToken.None);
        try
        {
            await files.DidNotReceive().GetActivityFilesAsync("event", "20", Arg.Any<CancellationToken>());
        }
        finally
        {
            firstLookup.SetResult([]);
        }
        var response = (OkObjectResult)await request;
        Assert.That(response.Value, Is.EqualTo(new[] { new UpcomingActivityWithFiles("event", "20") }));
    }

    [Test]
    public async Task ActivityFileControllerChecksUpcomingActivityBeforeListingOrDownloading()
    {
        var files = Substitute.For<IOsmSectionFilesClient>();
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.FindUpcomingAsync("event", "20", Arg.Any<CancellationToken>()).Returns(
            new UpcomingScoutsActivity("20", "event", "Event", new DateOnly(2099, 1, 1), null, null, null, null, null));
        upcoming.FindUpcomingForDownloadAsync("event", "20", Arg.Any<CancellationToken>()).Returns(
            new UpcomingScoutsActivity("20", "event", "Event", new DateOnly(2099, 1, 1), null, null, null, null, null));
        files.GetActivityFilesAsync("event", "20", Arg.Any<CancellationToken>()).Returns([new ScoutsSectionFile("42", "Guide.pdf", 3)]);
        files.GetActivityFileAsync("event", "20", "42", Arg.Any<CancellationToken>()).Returns(new ScoutsSectionDownload("Guide.pdf", [1, 2, 3]));
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), upcoming,
            Substitute.For<IScoutsPostsClient>(), files, NullLogger<ScoutsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        Assert.That(((ObjectResult)await controller.GetUpcomingFiles("meeting", "20", CancellationToken.None)).StatusCode, Is.EqualTo(404));
        Assert.That(((ObjectResult)await controller.GetUpcomingFile("event", "21", "42", CancellationToken.None)).StatusCode, Is.EqualTo(404));
        Assert.That(((ObjectResult)await controller.GetUpcomingFile("event", "20", "../42", CancellationToken.None)).StatusCode, Is.EqualTo(400));
        await files.DidNotReceive().GetActivityFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        Assert.That(((OkObjectResult)await controller.GetUpcomingFiles("event", "20", CancellationToken.None)).Value,
            Is.EqualTo(new[] { new ScoutsSectionFile("42", "Guide.pdf", 3) }));
        var download = (FileContentResult)await controller.GetUpcomingFile("event", "20", "42", CancellationToken.None);
        Assert.That(download.FileDownloadName, Is.EqualTo("Guide.pdf"));
        Assert.That(download.ContentType, Is.EqualTo("application/octet-stream"));
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));
        Assert.That(controller.Response.Headers.XContentTypeOptions.ToString(), Is.EqualTo("nosniff"));
    }

    [Test]
    public async Task ActivityFileControllerRelaysFailuresAndRejectsFileNotInManifest()
    {
        var files = Substitute.For<IOsmSectionFilesClient>();
        var upcoming = Substitute.For<IOsmUpcomingClient>();
        upcoming.FindUpcomingAsync("event", "20", Arg.Any<CancellationToken>()).Returns(
            new UpcomingScoutsActivity("20", "event", "Event", new DateOnly(2099, 1, 1), null, null, null, null, null));
        upcoming.FindUpcomingForDownloadAsync("event", "20", Arg.Any<CancellationToken>()).Returns(
            new UpcomingScoutsActivity("20", "event", "Event", new DateOnly(2099, 1, 1), null, null, null, null, null));
        files.GetActivityFilesAsync("event", "20", Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<ScoutsSectionFile>>>(_ => throw new OsmTokenException(429, "30"));
        files.GetActivityFileAsync("event", "20", "43", Arg.Any<CancellationToken>())
            .Returns((ScoutsSectionDownload?)null);
        var controller = new ScoutsController(Substitute.For<IScoutsOsmClient>(), upcoming,
            Substitute.For<IScoutsPostsClient>(), files, NullLogger<ScoutsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var error = (ObjectResult)await controller.GetUpcomingFiles("event", "20", CancellationToken.None);
        Assert.That(error.StatusCode, Is.EqualTo(429));
        Assert.That(controller.Response.Headers.RetryAfter.ToString(), Is.EqualTo("30"));
        var missing = (ObjectResult)await controller.GetUpcomingFile("event", "20", "43", CancellationToken.None);
        Assert.That(missing.StatusCode, Is.EqualTo(404));
    }

    private static OsmSectionFilesClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> respond,
        ILogger<OsmSectionFilesClient>? logger = null)
    {
        var tokens = Substitute.For<IOsmTokenClient>();
        tokens.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Osm:SectionId"] = "123" }).Build();
        return new OsmSectionFilesClient(new HttpClient(new StubHandler(respond)), tokens, config, logger ?? NullLogger<OsmSectionFilesClient>.Instance);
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

    private sealed class RecordingLogger : ILogger<OsmSectionFilesClient>
    {
        public List<string> Warnings { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                Warnings.Add(formatter(state, exception));
        }
    }
}
