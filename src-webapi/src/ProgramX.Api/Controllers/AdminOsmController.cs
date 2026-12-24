using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgramX.Api.Osm;
using ProgramX.Contract;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/admin/osm")]
[Authorize(Roles = ProgramXConstants.AdminRole)]
public sealed class AdminOsmController(IOsmTokenClient tokenClient) : ControllerBase
{
    [HttpPost("verify")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
    public async Task<IActionResult> Verify(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            await tokenClient.GetAccessTokenAsync(cancellationToken);
            return NoContent();
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
            {
                Response.Headers.RetryAfter = exception.RetryAfter;
            }
            return ErrorResponseFactory.Create(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable,
                "OSM authentication is unavailable.");
        }
    }
}
