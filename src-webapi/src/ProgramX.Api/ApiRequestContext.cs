using Microsoft.AspNetCore.Http;
using ProgramX.Contract;

namespace ProgramX.Api;

public static class ApiRequestContext
{
    private const string Key = "programx.correlation";

    public static Guid GetCorrelationId(this HttpContext context)
    {
        if (context.Items.TryGetValue(Key, out var value) && value is Guid id)
        {
            return id;
        }
        var created = Guid.NewGuid();
        context.Items[Key] = created;
        return created;
    }

    public static object CorrelationDetails(this HttpContext context) => new { correlationId = context.GetCorrelationId() };
}

/// <summary>
/// Assigns a correlation ID before any work can fail and records privacy-safe request metadata:
/// correlation ID, route template, verb, status and duration. No URLs, query strings, IPs or identities are logged.
/// </summary>
public sealed partial class RequestMetadataMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestMetadataMiddleware> _logger;

    public RequestMetadataMiddleware(RequestDelegate next, ILogger<RequestMetadataMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.GetCorrelationId();
        context.Response.Headers[ProgramXConstants.CorrelationIdHeader] = correlationId.ToString();
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            await _next(context);
        }
        finally
        {
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
            Completed(_logger, correlationId, context.Request.Method, route, context.Response.StatusCode,
                (long)System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information,
        Message = "Request {CorrelationId} {Method} {Route} responded {Status} in {DurationMs} ms")]
    private static partial void Completed(ILogger logger, Guid correlationId, string method, string route, int status, long durationMs);
}

public static partial class ExceptionLog
{
    [LoggerMessage(EventId = 1002, Level = LogLevel.Error,
        Message = "Unhandled failure {Category} on {Route} correlation {CorrelationId}. Stack: {StackTrace}")]
    public static partial void Unhandled(ILogger logger, string category, string route, Guid correlationId, string? stackTrace);
}
