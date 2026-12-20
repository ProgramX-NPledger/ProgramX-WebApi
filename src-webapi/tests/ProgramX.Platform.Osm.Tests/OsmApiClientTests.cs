using System.Net;
using ProgramX.Domain.Scouts;

namespace ProgramX.Platform.Osm.Tests;

public class OsmApiClientTests
{
    [Test]
    public async Task OsmRateLimitIsRelayedWithRetryAfterAndNeverRetried()
    {
        var (client, _, transport, _, _, _, _) = Fixtures.CreatePipeline();
        transport.Enqueue(HttpStatusCode.TooManyRequests, "{}", r => r.Headers.RetryAfter = new(TimeSpan.FromSeconds(42)));

        var ex = await Assert.ThrowsAsync<ScoutsContentException>(() => client.GetJsonAsync("Test", "/ext/programme/", default));

        Assert.That(ex!.Kind, Is.EqualTo(ScoutsFailureKind.RateLimited));
        Assert.That(ex.RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(42)));
        Assert.That(transport.Requests, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task RateLimitWithoutRetryAfterDoesNotInventOne()
    {
        var (client, _, transport, _, _, _, _) = Fixtures.CreatePipeline();
        transport.Enqueue(HttpStatusCode.TooManyRequests);

        var ex = await Assert.ThrowsAsync<ScoutsContentException>(() => client.GetJsonAsync("Test", "/x", default));

        Assert.That(ex!.RetryAfter, Is.Null);
    }

    [Test]
    public async Task TransientFailuresAreRetriedWithBoundedAttempts()
    {
        var (client, logs, transport, _, _, _, _) = Fixtures.CreatePipeline();
        transport.Enqueue(HttpStatusCode.ServiceUnavailable).Enqueue(HttpStatusCode.BadGateway).Enqueue(HttpStatusCode.OK, "{\"ok\":true}");

        using var document = await client.GetJsonAsync("Test", "/x", default);

        Assert.That(document.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(transport.Requests, Has.Count.EqualTo(3));
        Assert.That(logs.Messages.Count(m => m.Contains("attempt")), Is.EqualTo(3));
    }

    [Test]
    public async Task PersistentFailureStopsAfterMaxRetriesAndReportsUnavailable()
    {
        var (client, _, transport, _, _, _, _) = Fixtures.CreatePipeline();
        for (var i = 0; i < 3; i++)
        {
            transport.Enqueue(HttpStatusCode.ServiceUnavailable);
        }

        var ex = await Assert.ThrowsAsync<ScoutsContentException>(() => client.GetJsonAsync("Test", "/x", default));

        Assert.That(ex!.Kind, Is.EqualTo(ScoutsFailureKind.Unavailable));
        Assert.That(transport.Requests, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task UpstreamTimeoutIsReportedAndNotRetried()
    {
        var options = Fixtures.Options(o => o.RequestTimeoutSeconds = 1);
        var (client, _, transport, _, _, _, _) = Fixtures.CreatePipeline(options);
        transport.Enqueue(_ => throw new TaskCanceledException());

        var ex = await Assert.ThrowsAsync<ScoutsContentException>(() => client.GetJsonAsync("Test", "/x", default));

        Assert.That(ex!.Kind, Is.EqualTo(ScoutsFailureKind.Timeout));
        Assert.That(transport.Requests, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task CallerCancellationIsNotConvertedIntoAFailure()
    {
        var (client, logs, transport, _, _, _, _) = Fixtures.CreatePipeline();
        transport.Enqueue(_ => throw new TaskCanceledException());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(() => client.GetJsonAsync("Test", "/x", cts.Token));
        Assert.That(logs.Messages, Has.None.Contains("timeout"));
    }

    [Test]
    public async Task UpstreamAuthFailureIsAnOperationalErrorAfterOneRefreshAttempt()
    {
        var (client, _, transport, _, _, tokenTransport, _) = Fixtures.CreatePipeline();
        transport.Enqueue(HttpStatusCode.Unauthorized).Enqueue(HttpStatusCode.Unauthorized);
        tokenTransport.Enqueue(HttpStatusCode.OK, "{\"access_token\":\"new-access\",\"expires_in\":3600}");

        var ex = await Assert.ThrowsAsync<ScoutsContentException>(() => client.GetJsonAsync("Test", "/x", default));

        Assert.That(ex!.Kind, Is.EqualTo(ScoutsFailureKind.NotConfigured));
        Assert.That(transport.Authorizations, Is.EqualTo(new[] { "access-token-value", "new-access" }));
    }

    [Test]
    public async Task JavaScriptWrappedPayloadsAreParsed()
    {
        var (client, _, transport, _, _, _, _) = Fixtures.CreatePipeline();
        transport.Enqueue(HttpStatusCode.OK, "var data_holder = {\"a\":1};");

        using var document = await client.GetJsonAsync("Test", "/x", default);

        Assert.That(document.RootElement.GetProperty("a").GetInt32(), Is.EqualTo(1));
    }

    [Test]
    public async Task MalformedPayloadIsAnInvalidResponse()
    {
        var (client, _, transport, _, _, _, _) = Fixtures.CreatePipeline();
        transport.Enqueue(HttpStatusCode.OK, "<html>nope</html>");

        var ex = await Assert.ThrowsAsync<ScoutsContentException>(() => client.GetJsonAsync("Test", "/x", default));

        Assert.That(ex!.Kind, Is.EqualTo(ScoutsFailureKind.InvalidResponse));
    }

    [Test]
    public async Task EveryAttemptIsLoggedWithoutUrlsQueryStringsBodiesOrCredentials()
    {
        var (client, logs, transport, _, _, _, _) = Fixtures.CreatePipeline();
        transport.Enqueue(HttpStatusCode.ServiceUnavailable, "{\"member\":\"Jamie River\"}")
            .Enqueue(HttpStatusCode.OK, "{\"member\":\"Jamie River\"}");

        using var document = await client.GetJsonAsync("ProgrammeDetail", "/ext/programme/?action=getProgramme&eveningid=9500001&secret=hunter2", default);

        var text = string.Join('\n', logs.Messages);
        Assert.That(text, Does.Contain("ProgrammeDetail").And.Contain("503").And.Contain("200"));
        Assert.That(text, Does.Not.Contain("onlinescoutmanager").And.Not.Contain("hunter2").And.Not.Contain("9500001")
            .And.Not.Contain("Jamie").And.Not.Contain("access-token-value").And.Not.Contain("Bearer"));
    }

    [Test]
    public async Task DownloadsLargerThanTheLimitAreRejectedBeforeStreaming()
    {
        var (client, _, transport, _, _, _, _) = Fixtures.CreatePipeline(Fixtures.Options(o => o.MaxDownloadBytes = 10));
        transport.Enqueue(HttpStatusCode.OK, new string('x', 50));

        var ex = await Assert.ThrowsAsync<ScoutsContentException>(() => client.GetDownloadAsync("Download", "/f", default));

        Assert.That(ex!.Kind, Is.EqualTo(ScoutsFailureKind.InvalidResponse));
    }

    [Test]
    public async Task DownloadSizeLimitIsEnforcedWhileStreaming()
    {
        var (client, _, transport, _, _, _, _) = Fixtures.CreatePipeline(Fixtures.Options(o => o.MaxDownloadBytes = 10));
        transport.Enqueue(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new UnknownLengthContent(new string('x', 50)) });

        await using var download = await client.GetDownloadAsync("Download", "/f", default);

        await Assert.ThrowsAsync<ScoutsContentException>(async () => await download.Content.CopyToAsync(Stream.Null));
    }

    private sealed class UnknownLengthContent(string text) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
            stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(text)).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
