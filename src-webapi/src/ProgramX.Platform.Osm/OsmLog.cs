using Microsoft.Extensions.Logging;

namespace ProgramX.Platform.Osm;

internal static partial class OsmLog
{
    // Only allowlisted metadata: no URLs, query strings, bodies, identifiers, headers or exception text.
    [LoggerMessage(EventId = 2001, Level = LogLevel.Information,
        Message = "OSM request {Operation} {Method} attempt {Attempt} outcome {Outcome} status {Status} in {DurationMs} ms retryAfterSeconds {RetryAfterSeconds} correlation {CorrelationId}")]
    public static partial void Attempt(ILogger logger, string operation, string method, int attempt, string outcome, int status, long durationMs, int retryAfterSeconds, Guid correlationId);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning,
        Message = "OSM operation {Operation} failed with category {Category} correlation {CorrelationId}")]
    public static partial void Failure(ILogger logger, string operation, string category, Guid correlationId);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Warning,
        Message = "OSM authorisation state changed: {Change}")]
    public static partial void Authorisation(ILogger logger, string change);
}
