using Microsoft.Extensions.Options;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Platform.Osm;

internal sealed class OsmConcurrencyGate
{
    public OsmConcurrencyGate(IOptions<OsmOptions> options)
    {
        Semaphore = new SemaphoreSlim(Math.Max(1, options.Value.MaxConcurrentRequests));
    }

    public SemaphoreSlim Semaphore { get; }
}

internal sealed class OsmConcurrencyHandler : DelegatingHandler
{
    private readonly OsmConcurrencyGate _gate;

    public OsmConcurrencyHandler(OsmConcurrencyGate gate)
    {
        _gate = gate;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await _gate.Semaphore.WaitAsync(cancellationToken);
        try
        {
            // Headers-only completion releases the slot; streamed bodies are bounded separately by the size limit.
            return await base.SendAsync(request, cancellationToken);
        }
        finally
        {
            _gate.Semaphore.Release();
        }
    }
}
