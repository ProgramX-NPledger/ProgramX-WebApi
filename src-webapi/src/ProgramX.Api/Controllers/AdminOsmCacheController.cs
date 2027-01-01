using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgramX.Api.Osm;
using ProgramX.Api.Scouts;
using ProgramX.Contract;

namespace ProgramX.Api.Controllers;

/// <summary>OSM connectivity, cache time, and requested and reported granted scopes.</summary>
public sealed record AdminOsmStatusResponse(string Health, DateTimeOffset? LatestCachedAt,
    string[]? RequestedScopes, string[]? GrantedScopes);

[ApiController]
[Route("api/admin/osm/cache")]
[Authorize(Roles = ProgramXConstants.AdminRole)]
public sealed class AdminOsmCacheController(OsmCache cache) : ControllerBase
{
    [HttpGet("status")]
    [ProducesResponseType<AdminOsmStatusResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminOsmStatusResponse>> Status(
        [FromServices] OsmUpcomingClient live, [FromServices] OsmTokenEndpoint tokenEndpoint,
        [FromServices] IOsmTokenStore tokenStore, [FromServices] ILogger<AdminOsmCacheController> logger,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var latestCachedAt = await cache.GetLatestStoredAtAsync(cancellationToken);
        var health = "healthy";
        try
        {
            await live.CheckHealthAsync(cancellationToken);
        }
        catch (OsmTokenException exception)
        {
            logger.LogWarning("OSM health check failed with status {StatusCode}.", exception.StatusCode);
            health = "unhealthy";
        }
        var requestedScopes = tokenEndpoint.TryGetAuthorizationScopes(out var configuredScopes) ? configuredScopes.Split(' ') : null;
        string? grantedScopes = null;
        try
        {
            grantedScopes = await tokenStore.ExecuteAsync<string?>(
                existing => Task.FromResult<(OsmTokens?, string?)>((null, existing?.GrantedScopes)), cancellationToken);
        }
        catch (OsmTokenException exception)
        {
            logger.LogWarning("OSM granted scopes are unavailable with status {StatusCode}.", exception.StatusCode);
        }
        return Ok(new AdminOsmStatusResponse(health, latestCachedAt, requestedScopes, grantedScopes?.Split(' ')));
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Flush(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        await cache.FlushAsync(cancellationToken);
        return NoContent();
    }
}
