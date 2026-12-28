using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgramX.Contract;

namespace ProgramX.Api.ScoutMessages;

/// <summary>Public Scouts messages and scouting-role message management.</summary>
[ApiController]
[Route("api/scouts/messages")]
public sealed class ScoutMessagesController(IScoutMessagesService messages) : ControllerBase
{
    /// <summary>Returns non-expired, non-deleted messages, newest first.</summary>
    [AllowAnonymous]
    [HttpGet]
    [EndpointSummary("List active Scouts messages")]
    [ProducesResponseType(typeof(IReadOnlyList<ScoutMessageDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActive(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await messages.GetActiveAsync(cancellationToken));
    }

    /// <summary>Returns a page of non-deleted messages, including expired messages.</summary>
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpGet("manage")]
    [EndpointSummary("List messages for management")]
    [ProducesResponseType(typeof(ScoutMessagePageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetPage([FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        try { return Ok(await messages.GetPageAsync(page, pageSize, cancellationToken)); }
        catch (ScoutMessageValidationException exception) { return Error(400, ProgramXConstants.ErrorCodes.BadRequest, exception.Message); }
    }

    /// <summary>Returns one non-deleted message to a message manager.</summary>
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpGet("manage/{id:guid}")]
    [EndpointSummary("Get a managed message")]
    [ProducesResponseType(typeof(ScoutMessageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await messages.GetByIdAsync(id, cancellationToken);
        return result is null ? Error(404, ProgramXConstants.ErrorCodes.NotFound, "The message was not found.") : Ok(result);
    }

    /// <summary>Creates a message immediately with an optional local expiration.</summary>
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpPost]
    [EndpointSummary("Create a Scouts message")]
    [ProducesResponseType(typeof(ScoutMessageDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Add([FromBody] CreateScoutMessageRequest? request, CancellationToken cancellationToken)
    {
        if (request is null) return Error(400, ProgramXConstants.ErrorCodes.BadRequest, "A message is required.");
        if (!TryGetUserId(out var userId)) return Error(401, ProgramXConstants.ErrorCodes.Unauthorized, "A valid authenticated identity is required.");
        try
        {
            var result = await messages.AddAsync(request, userId, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
        }
        catch (ScoutMessageValidationException exception) { return Error(400, ProgramXConstants.ErrorCodes.BadRequest, exception.Message); }
    }

    /// <summary>Soft-deletes selected messages as a single operation.</summary>
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpPost("bulk-delete")]
    [EndpointSummary("Soft-delete selected Scouts messages")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> BulkDelete([FromBody] DeleteScoutMessagesRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Ids is null) return Error(400, ProgramXConstants.ErrorCodes.BadRequest, "Select messages to delete.");
        if (!TryGetUserId(out var userId)) return Error(401, ProgramXConstants.ErrorCodes.Unauthorized, "A valid authenticated identity is required.");
        try
        {
            return await messages.SoftDeleteAsync(request.Ids, userId, cancellationToken)
                ? NoContent() : Error(404, ProgramXConstants.ErrorCodes.NotFound, "One or more messages were not found.");
        }
        catch (ScoutMessageValidationException exception) { return Error(400, ProgramXConstants.ErrorCodes.BadRequest, exception.Message); }
    }

    private bool TryGetUserId(out Guid userId) => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    private ObjectResult Error(int status, string code, string message) =>
        ErrorResponseFactory.Create(status, code, message,
            new Dictionary<string, string> { ["correlationId"] = HttpContext.TraceIdentifier });
}
