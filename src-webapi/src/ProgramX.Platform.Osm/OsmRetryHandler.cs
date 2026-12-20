using System.Net;
using Microsoft.Extensions.Options;
using ProgramX.Domain.Scouts;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Platform.Osm;

/// <summary>Retries safe reads with bounded backoff. A 429 is returned immediately and never retried.</summary>
internal sealed class OsmRetryHandler : DelegatingHandler
{
    private readonly OsmOptions _options;

    public OsmRetryHandler(IOptions<OsmOptions> options)
    {
        _options = options.Value;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Get)
        {
            return await base.SendAsync(request, cancellationToken);
        }

        var maxAttempts = Math.Max(0, _options.MaxRetries) + 1;
        for (var attempt = 1; ; attempt++)
        {
            var current = attempt == 1 ? request : OsmRequestOptions.Clone(request);
            current.Options.Set(OsmRequestOptions.Attempt, attempt);

            HttpResponseMessage? response = null;
            ScoutsContentException? failure = null;
            try
            {
                response = await base.SendAsync(current, cancellationToken);
            }
            catch (ScoutsContentException ex) when (ex.Kind == ScoutsFailureKind.Unavailable)
            {
                failure = ex;
            }

            var retryable = failure is not null
                || response!.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout or HttpStatusCode.InternalServerError;
            if (!retryable || attempt >= maxAttempts)
            {
                return failure is null ? response! : throw failure;
            }

            response?.Dispose();
            var delay = TimeSpan.FromMilliseconds(_options.RetryBaseDelayMilliseconds * Math.Pow(2, attempt - 1));
            await Task.Delay(delay, cancellationToken);
        }
    }
}
