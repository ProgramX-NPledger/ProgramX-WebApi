using System.Net;
using System.Text;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using ProgramX.Api.Controllers;
using ProgramX.Api.Osm;
using ProgramX.Contract;

namespace ProgramX.Api.Tests;

[TestFixture]
public sealed class OsmTokenClientTests
{
    [TestCase("basic")]
    [TestCase("form")]
    public async Task SendsClientCredentialsAndScopesWithoutPersistingToken(string authentication)
    {
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"access_token":"synthetic-token","token_type":"Bearer"}""", Encoding.UTF8, "application/json")
        }));
        var logger = new RecordingLogger<OsmTokenClient>();
        var client = CreateClient(handler, logger, authentication);

        Assert.That(await client.GetAccessTokenAsync(CancellationToken.None), Is.EqualTo("synthetic-token"));
        Assert.That(await client.GetAccessTokenAsync(CancellationToken.None), Is.EqualTo("synthetic-token"));
        Assert.That(handler.Count, Is.EqualTo(2));
        Assert.That(handler.Uri, Is.EqualTo("https://www.onlinescoutmanager.co.uk/oauth/token"));
        Assert.That(handler.Body, Does.Contain("grant_type=client_credentials"));
        Assert.That(handler.Body, Does.Contain("scope=section%3Aevent%3Aread+section%3Aprogramme%3Aread"));
        if (authentication == "basic")
        {
            Assert.That(handler.Authorization, Is.EqualTo("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("client%3Aid:secret%2Bvalue"))));
            Assert.That(handler.Body, Does.Not.Contain("secret"));
        }
        else
        {
            Assert.That(handler.Authorization, Is.Null);
            Assert.That(handler.Body, Does.Contain("client_id=client%3Aid"));
            Assert.That(handler.Body, Does.Contain("client_secret=secret%2Bvalue"));
        }
        Assert.That(string.Join(" ", logger.Messages), Does.Not.Contain("synthetic-token").And.Not.Contain("secret"));
    }

    [TestCase(HttpStatusCode.Unauthorized, "{}", 502)]
    [TestCase(HttpStatusCode.OK, "not json", 502)]
    [TestCase(HttpStatusCode.OK, """{"access_token":"token","token_type":"unexpected"}""", 502)]
    [TestCase(HttpStatusCode.TooManyRequests, "{}", 429)]
    public async Task FailsClosedForUpstreamErrors(HttpStatusCode status, string body, int expected)
    {
        var handler = new StubHandler((_, _) =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body) };
            if (status == HttpStatusCode.TooManyRequests)
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
            return Task.FromResult(response);
        });
        var client = CreateClient(handler, new RecordingLogger<OsmTokenClient>());
        var error = await Assert.ThrowsAsync<OsmTokenException>(async () => await client.GetAccessTokenAsync(CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(expected));
        Assert.That(error.RetryAfter, Is.EqualTo(status == HttpStatusCode.TooManyRequests ? "30" : null));
    }

    [Test]
    public async Task MissingCredentialsDoNotCallOsm()
    {
        var handler = new StubHandler((_, _) => throw new AssertionException("Unexpected HTTP request"));
        var client = new OsmTokenClient(new HttpClient(handler), new ConfigurationBuilder().Build(), new RecordingLogger<OsmTokenClient>());
        var error = await Assert.ThrowsAsync<OsmTokenException>(async () => await client.GetAccessTokenAsync(CancellationToken.None));
        Assert.That(error!.StatusCode, Is.EqualTo(503));
        Assert.That(handler.Count, Is.Zero);
    }

    [Test]
    public async Task UpstreamErrorsDoNotExposeResponseContent()
    {
        var logger = new RecordingLogger<OsmTokenClient>();
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("synthetic-secret-response")
        }));
        var error = await Assert.ThrowsAsync<OsmTokenException>(async () =>
            await CreateClient(handler, logger).GetAccessTokenAsync(CancellationToken.None));
        Assert.That(error!.ToString(), Does.Not.Contain("synthetic-secret-response"));
        Assert.That(string.Join(" ", logger.Messages), Does.Not.Contain("synthetic-secret-response").And.Not.Contain("secret+value"));
    }

    [Test]
    public async Task VerifyRequiresAdminAndDoesNotReturnToken()
    {
        var attribute = (AuthorizeAttribute)Attribute.GetCustomAttribute(typeof(AdminOsmController), typeof(AuthorizeAttribute))!;
        Assert.That(attribute.Roles, Is.EqualTo(ProgramXConstants.AdminRole));
        var tokenClient = Substitute.For<IOsmTokenClient>();
        tokenClient.GetAccessTokenAsync(Arg.Any<CancellationToken>()).Returns("synthetic-token");
        var controller = new AdminOsmController(tokenClient)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        Assert.That(await controller.Verify(CancellationToken.None), Is.TypeOf<NoContentResult>());
        Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));
    }

    [Test]
    public async Task VerifyRelaysRateLimitWithoutReturningUpstreamDetails()
    {
        var tokenClient = Substitute.For<IOsmTokenClient>();
        tokenClient.GetAccessTokenAsync(Arg.Any<CancellationToken>())
            .Returns<Task<string>>(_ => throw new OsmTokenException(429, "30"));
        var controller = new AdminOsmController(tokenClient)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var result = (ObjectResult)await controller.Verify(CancellationToken.None);
        Assert.That(result.StatusCode, Is.EqualTo(429));
        Assert.That(controller.Response.Headers.RetryAfter.ToString(), Is.EqualTo("30"));
    }

    [Test]
    public void OsmDependencyTelemetryIsDiscarded()
    {
        var sink = new TelemetrySink();
        var processor = new OsmDependencyTelemetryProcessor(sink);
        processor.Process(new DependencyTelemetry { Target = "www.onlinescoutmanager.co.uk", Data = "https://www.onlinescoutmanager.co.uk/oauth/token" });
        processor.Process(new DependencyTelemetry { Target = "other.example", Data = "https://other.example/" });
        Assert.That(sink.Items, Has.Count.EqualTo(1));
    }

    private static OsmTokenClient CreateClient(StubHandler handler, ILogger<OsmTokenClient> logger, string authentication = "basic")
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Osm:ClientId"] = "client:id",
            ["Osm:ClientSecret"] = "secret+value",
            ["Osm:ClientAuthentication"] = authentication
        }).Build();
        return new OsmTokenClient(new HttpClient(handler), configuration, logger);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public int Count { get; private set; }
        public string? Uri { get; private set; }
        public string? Body { get; private set; }
        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            Uri = request.RequestUri?.ToString();
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            return await respond(request, cancellationToken);
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }

    private sealed class TelemetrySink : ITelemetryProcessor
    {
        public List<ITelemetry> Items { get; } = [];
        public void Process(ITelemetry item) => Items.Add(item);
    }
}
