using System.Net;
using System.Net.Http.Headers;

namespace ProgramX.Platform.Osm;

/// <summary>Adds the server-side OSM access token. On a 401 the token is refreshed once and the request replayed.</summary>
internal sealed class OsmBearerHandler : DelegatingHandler
{
    private readonly IOsmTokenService _tokens;

    public OsmBearerHandler(IOsmTokenService tokens)
    {
        _tokens = tokens;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await _tokens.GetAccessTokenAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        response.Dispose();
        var refreshed = await _tokens.RefreshAsync(token, cancellationToken);
        var replay = OsmRequestOptions.Clone(request);
        replay.Headers.Authorization = new AuthenticationHeaderValue("Bearer", refreshed);
        return await base.SendAsync(replay, cancellationToken);
    }
}
