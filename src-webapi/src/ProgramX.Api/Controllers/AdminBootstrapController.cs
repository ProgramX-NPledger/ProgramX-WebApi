using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgramX.Api.Bootstrap;
using ProgramX.Contract;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/admin/bootstrap")]
[BootstrapProtected]
public sealed class AdminBootstrapController(
    IAdministratorBootstrapService bootstrap,
    ILogger<AdminBootstrapController> logger) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Create([FromBody] BootstrapAdminRequest request, CancellationToken cancellationToken)
    {
        var result = await bootstrap.CreateAsync("admin", request.Email, request.Password, cancellationToken);
        if (result == BootstrapResult.AlreadyExists)
        {
            logger.LogWarning("Administrator bootstrap denied: an account already exists. Trace {TraceId}", HttpContext.TraceIdentifier);
            return ErrorResponseFactory.Create(409, ProgramXConstants.ErrorCodes.Conflict, "Administrator bootstrap is unavailable because an account already exists.");
        }

        if (result == BootstrapResult.InvalidInput)
        {
            logger.LogWarning("Administrator bootstrap denied: invalid account details. Trace {TraceId}", HttpContext.TraceIdentifier);
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "A valid email and a password meeting the password policy are required.");
        }

        if (result == BootstrapResult.DatabaseUnsupported)
        {
            logger.LogError("Administrator bootstrap unavailable: a relational database is required. Trace {TraceId}", HttpContext.TraceIdentifier);
            return ErrorResponseFactory.Create(503, ProgramXConstants.ErrorCodes.ServiceUnavailable, "Administrator bootstrap requires a relational database.");
        }

        if (result != BootstrapResult.Created)
        {
            throw new InvalidOperationException("Unexpected administrator bootstrap result.");
        }

        logger.LogInformation("Administrator bootstrap succeeded. Trace {TraceId}", HttpContext.TraceIdentifier);
        return Ok(new { username = "admin" });
    }
}
