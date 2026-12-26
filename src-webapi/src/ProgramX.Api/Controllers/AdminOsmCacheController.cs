using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgramX.Api.Osm;
using ProgramX.Contract;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/admin/osm/cache")]
[Authorize(Roles = ProgramXConstants.AdminRole)]
public sealed class AdminOsmCacheController(OsmCache cache) : ControllerBase
{
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Flush(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        await cache.FlushAsync(cancellationToken);
        return NoContent();
    }
}
