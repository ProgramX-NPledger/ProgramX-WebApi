using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProgramX.Domain.Scouts;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Platform.Osm;

/// <summary>
/// Logs every outbound attempt with privacy-safe metadata and enforces the per-attempt timeout.
/// Transport failures are converted to <see cref="ScoutsContentException"/> so exception text never propagates.
/// </summary>
internal sealed class OsmLoggingHandler : DelegatingHandler
{
    private readonly ILogger<OsmLoggingHandler> _logger;
    private readonly TimeSpan _timeout;

    public OsmLoggingHandler(ILogger<OsmLoggingHandler> logger, IOptions<OsmOptions> options)
    {
        _logger = logger;
        _timeout = TimeSpan.FromSeconds(Math.Max(1, options.Value.RequestTimeoutSeconds));
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Options.TryGetValue(OsmRequestOptions.Operation, out var operation);
        request.Options.TryGetValue(OsmRequestOptions.CorrelationId, out var correlationId);
        request.Options.TryGetValue(OsmRequestOptions.Attempt, out var attempt);
        operation ??= "unknown";
        attempt = Math.Max(attempt, 1);
        var method = request.Method.Method;

        var stopwatch = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);

        try
        {
            var response = await base.SendAsync(request, timeout.Token);
            var retryAfter = OsmApiClient.ParseRetryAfter(response);
            OsmLog.Attempt(_logger, operation, method, attempt, "response", (int)response.StatusCode,
                stopwatch.ElapsedMilliseconds, retryAfter is null ? -1 : (int)retryAfter.Value.TotalSeconds, correlationId);
            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            OsmLog.Attempt(_logger, operation, method, attempt, "cancelled", 0, stopwatch.ElapsedMilliseconds, -1, correlationId);
            throw;
        }
        catch (OperationCanceledException ex)
        {
            OsmLog.Attempt(_logger, operation, method, attempt, "timeout", 0, stopwatch.ElapsedMilliseconds, -1, correlationId);
            throw new ScoutsContentException(ScoutsFailureKind.Timeout, inner: ex);
        }
        catch (HttpRequestException ex)
        {
            OsmLog.Attempt(_logger, operation, method, attempt, "network_error", 0, stopwatch.ElapsedMilliseconds, -1, correlationId);
            throw new ScoutsContentException(ScoutsFailureKind.Unavailable, inner: ex);
        }
    }
}
