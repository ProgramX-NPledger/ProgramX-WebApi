using System.Net;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Platform.Osm.Tests;

internal sealed class StubHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _responses = new();
    public List<string> Requests { get; } = [];
    public List<string?> Authorizations { get; } = [];

    public StubHandler Enqueue(Func<HttpRequestMessage, HttpResponseMessage> response)
    {
        _responses.Enqueue(response);
        return this;
    }

    public StubHandler Enqueue(HttpStatusCode status, string body = "{}", Action<HttpResponseMessage>? configure = null) =>
        Enqueue(_ =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            configure?.Invoke(response);
            return response;
        });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!.ToString());
        Authorizations.Add(request.Headers.Authorization?.Parameter);
        return Task.FromResult(_responses.Dequeue()(request));
    }
}

internal sealed class CapturingLoggerProvider : ILoggerProvider
{
    public List<string> Messages { get; } = [];

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(Messages);
    public void Dispose() { }

    private sealed class CapturingLogger(List<string> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (messages)
            {
                messages.Add(formatter(state, exception));
            }
        }
    }
}

internal sealed class InMemoryCredentialStore : IOsmCredentialStore
{
    public OsmStoredCredentials? Current { get; set; }

    public Task<OsmStoredCredentials?> GetAsync(CancellationToken cancellationToken) => Task.FromResult(Current);

    public Task<OsmCredentialSaveResult> SaveAsync(OsmStoredCredentials credentials, Guid? expectedVersion, CancellationToken cancellationToken)
    {
        if (Current?.Version != expectedVersion)
        {
            return Task.FromResult(OsmCredentialSaveResult.Conflict);
        }
        Current = credentials;
        return Task.FromResult(OsmCredentialSaveResult.Saved);
    }
}

internal sealed class StubTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

internal static class Fixtures
{
    public static OsmOptions Options(Action<OsmOptions>? configure = null)
    {
        var options = new OsmOptions
        {
            ClientId = "test-client",
            SectionId = "45002",
            RedirectUri = "https://app.example.test/osm/callback",
            RetryBaseDelayMilliseconds = 1,
            RequestTimeoutSeconds = 5,
            Publication = new OsmPublicationOptions { ApprovedMeetingIds = ["9500001"], ApprovedEventIds = ["1700001"] }
        };
        configure?.Invoke(options);
        return options;
    }

    /// <summary>Builds the real handler pipeline around a stub transport, returning the typed client and captured logs.</summary>
    public static (IOsmApiClient Client, CapturingLoggerProvider Logs, StubHandler Transport, IOsmTokenService Tokens, InMemoryCredentialStore Store, StubHandler TokenTransport, StubTime Time)
        CreatePipeline(OsmOptions? options = null, bool authorised = true)
    {
        options ??= Options();
        var logs = new CapturingLoggerProvider();
        var transport = new StubHandler();
        var tokenTransport = new StubHandler();
        var time = new StubTime(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));
        var store = new InMemoryCredentialStore();

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(logs));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(options));
        services.AddSingleton<TimeProvider>(time);
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddSingleton<IOsmSecretProtector, OsmSecretProtector>();
        services.AddSingleton<IOsmCredentialStore>(store);
        services.AddSingleton<OsmConcurrencyGate>();
        services.AddSingleton<IOsmTokenService, OsmTokenService>();
        services.AddTransient<OsmConcurrencyHandler>();
        services.AddTransient<OsmRetryHandler>();
        services.AddTransient<OsmBearerHandler>();
        services.AddTransient<OsmLoggingHandler>();
        services.AddHttpClient(OsmTokenService.HttpClientName, c => c.Timeout = Timeout.InfiniteTimeSpan)
            .RemoveAllLoggers()
            .AddHttpMessageHandler<OsmLoggingHandler>()
            .ConfigurePrimaryHttpMessageHandler(() => tokenTransport);
        services.AddHttpClient<IOsmApiClient, OsmApiClient>(OsmApiClient.HttpClientName, c => c.Timeout = Timeout.InfiniteTimeSpan)
            .RemoveAllLoggers()
            .AddHttpMessageHandler<OsmConcurrencyHandler>()
            .AddHttpMessageHandler<OsmRetryHandler>()
            .AddHttpMessageHandler<OsmBearerHandler>()
            .AddHttpMessageHandler<OsmLoggingHandler>()
            .ConfigurePrimaryHttpMessageHandler(() => transport);

        var provider = services.BuildServiceProvider();
        if (authorised)
        {
            var protector = provider.GetRequiredService<IOsmSecretProtector>();
            store.Current = new OsmStoredCredentials(
                protector.Protect("client-secret-value"), protector.Protect("access-token-value"), protector.Protect("refresh-token-value"),
                time.Now.AddHours(1), Guid.NewGuid());
        }
        return (provider.GetRequiredService<IOsmApiClient>(), logs, transport, provider.GetRequiredService<IOsmTokenService>(), store, tokenTransport, time);
    }
}
