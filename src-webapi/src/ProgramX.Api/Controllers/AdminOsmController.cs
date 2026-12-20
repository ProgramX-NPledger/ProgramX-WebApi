using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgramX.Contract;
using ProgramX.Domain.Scouts;
using ProgramX.Platform.Osm;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/admin/osm")]
[Authorize(Policy = "admin")]
public sealed class AdminOsmController : ControllerBase
{
    private readonly IOsmTokenService _tokens;

    public AdminOsmController(IOsmTokenService tokens)
    {
        _tokens = tokens;
    }

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        var status = await _tokens.GetStatusAsync(cancellationToken);
        return Ok(new OsmStatusResponse(status.ClientConfigured, status.ClientSecretStored, status.Authorised, status.AccessTokenExpiresAt));
    }

    [HttpPut("client-secret")]
    public Task<IActionResult> SetClientSecret([FromBody] OsmClientSecretRequest request, CancellationToken cancellationToken) =>
        Guarded(async () =>
        {
            await _tokens.SetClientSecretAsync(request.ClientSecret, cancellationToken);
            return NoContent();
        });

    [HttpPost("authorize")]
    public Task<IActionResult> Authorize() =>
        Guarded(() => Task.FromResult<IActionResult>(Ok(new OsmAuthorizationStartResponse(_tokens.BeginAuthorization().AuthorizationUrl))));

    [HttpPost("exchange")]
    public Task<IActionResult> Exchange([FromBody] OsmAuthorizationCompleteRequest request, CancellationToken cancellationToken) =>
        Guarded(async () =>
        {
            if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.State))
            {
                return ScoutsErrorMapper.Validation(HttpContext, "code and state are required.");
            }
            await _tokens.CompleteAuthorizationAsync(request.Code, request.State, cancellationToken);
            return NoContent();
        });

    private async Task<IActionResult> Guarded(Func<Task<IActionResult>> action)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            return await action();
        }
        catch (ScoutsValidationException ex)
        {
            return ScoutsErrorMapper.Validation(HttpContext, ex.Message);
        }
        catch (ScoutsContentException ex)
        {
            return ScoutsErrorMapper.Map(HttpContext, ex);
        }
    }
}
