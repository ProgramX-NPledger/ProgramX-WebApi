using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ProgramX.Api.Osm;
using ProgramX.Contract;
using ProgramX.Domain;

namespace ProgramX.Api.ScoutScores;

/// <summary>Public score summaries and role-protected score management.</summary>
[ApiController]
[Route("api/scouts/scores")]
public sealed class ScoutScoresController(
    IScoutScoresService scores,
    ILogger<ScoutScoresController> logger,
    IAuthorizationService authorization) : ControllerBase
{
    private const long MaximumCsvBytes = 2 * 1024 * 1024;

    /// <summary>Lists OSM terms available to the public score dashboard.</summary>
    [EndpointSummary("List score terms")]
    [EndpointDescription("Returns OSM terms that can be selected on the public score dashboard.")]
    [AllowAnonymous]
    [HttpGet("terms")]
    [ProducesResponseType(typeof(IReadOnlyList<ScoutScoreTermDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTerms(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            return Ok(await scores.GetTermsAsync(cancellationToken));
        }
        catch (OsmTokenException exception)
        {
            return OsmError(exception, "Score terms are unavailable.");
        }
    }

    /// <summary>Lists the fixed score reason catalogue.</summary>
    [EndpointSummary("List score reasons")]
    [EndpointDescription("Returns the fixed reason catalogue and its signed score values.")]
    [AllowAnonymous]
    [HttpGet("reasons")]
    [ProducesResponseType(typeof(IReadOnlyList<ScoutScoreReasonDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReasons(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        cancellationToken.ThrowIfCancellationRequested();
        return Ok(await scores.GetReasonsAsync());
    }

    /// <summary>Returns chart and Patrol summaries for an OSM term.</summary>
    [EndpointSummary("Get the score dashboard")]
    [EndpointDescription("Returns cumulative Patrol chart data and weekly summaries without Member or score-entry identity. Undisplayed scores are included only for users with the scouting role.")]
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(ScoutScoreDashboardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDashboard([FromQuery] string? termId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var access = await authorization.AuthorizeAsync(User, ProgramXConstants.ScoutingRole);
            var result = await scores.GetDashboardAsync(termId, cancellationToken, access.Succeeded);
            return result is null
                ? Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The score term was not found.")
                : Ok(result);
        }
        catch (OsmTokenException exception)
        {
            return OsmError(exception, "Score data is unavailable.");
        }
    }

    /// <summary>Returns active scores for the protected management table.</summary>
    [EndpointSummary("List scores for management")]
    [EndpointDescription("Returns active score entries, including hidden scores, with sorting, filters, and pagination.")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpGet("manage")]
    [ProducesResponseType(typeof(ScoutScoreManagementPageDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetManagement(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        [FromQuery] string sortBy = "scoreDate",
        [FromQuery] string sortDirection = "desc",
        [FromQuery] string? termId = null,
        [FromQuery] int? score = null,
        [FromQuery] string? reasonId = null,
        [FromQuery] string? enteredBy = null,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        if (sortDirection is not ("asc" or "desc"))
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "Sort direction must be asc or desc.");
        try
        {
            var result = await scores.GetManagementPageAsync(
                new ScoutScoreManagementQuery(termId, score, reasonId, enteredBy, sortBy,
                    sortDirection == "desc", page, pageSize),
                cancellationToken);
            return Ok(result);
        }
        catch (ScoutScoreValidationException exception)
        {
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, exception.Message);
        }
    }

    /// <summary>Returns one active score to a score manager.</summary>
    [EndpointSummary("Get a managed score")]
    [EndpointDescription("Returns one active score entry to a user with the scouting role.")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpGet("manage/{id:guid}")]
    [ProducesResponseType(typeof(ScoutScoreManagementItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetManagementById(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await scores.GetManagementByIdAsync(id, cancellationToken);
        return result is null
            ? Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The score was not found.")
            : Ok(result);
    }

    /// <summary>Lists OSM Members and their Patrols for authorized score entry.</summary>
    [EndpointSummary("List Members for score entry")]
    [EndpointDescription("Returns active OSM Members and Patrols to a user with the scouting role.")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpGet("members")]
    [ProducesResponseType(typeof(IReadOnlyList<ScoutScoreMemberDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMembers(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            return Ok(await scores.GetMembersAsync(cancellationToken));
        }
        catch (OsmTokenException exception)
        {
            return OsmError(exception, "OSM Members are unavailable.", MemberAccessDeniedMessage);
        }
    }

    /// <summary>Adds one score for a Member in OSM.</summary>
    [EndpointSummary("Add a score")]
    [EndpointDescription("Creates one score after validating the OSM Member, reason, and score date.")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpPost]
    [ProducesResponseType(typeof(ScoutScoreManagementItemDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Add(
        [FromBody] CreateScoutScoreRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "A valid score request is required.");
        if (!TryGetUserId(out var userId))
            return Error(StatusCodes.Status401Unauthorized, ProgramXConstants.ErrorCodes.Unauthorized, "A valid authenticated identity is required.");
        try
        {
            var result = await scores.AddAsync(request, userId, cancellationToken);
            return CreatedAtAction(nameof(GetManagementById), new { id = result.Id }, result);
        }
        catch (ScoutScoreValidationException exception)
        {
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, exception.Message);
        }
        catch (OsmTokenException exception)
        {
            return OsmError(exception, "The score could not be added because OSM data is unavailable.", MemberAccessDeniedMessage);
        }
    }

    /// <summary>Previews a CSV without persisting any score records.</summary>
    [EndpointSummary("Preview a score CSV")]
    [EndpointDescription("Parses and validates CSV rows without writing scores.")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpPost("import/preview")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumCsvBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumCsvBytes)]
    [ProducesResponseType(typeof(ScoutScoreImportPreviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> PreviewImport([FromForm] IFormFile? file, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (file is null || file.Length == 0)
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "Choose a non-empty CSV file.");
        if (file.Length > MaximumCsvBytes)
            return Error(StatusCodes.Status413PayloadTooLarge, ProgramXConstants.ErrorCodes.BadRequest, "The CSV file exceeds the 2 MB limit.");

        try
        {
            using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var csv = await reader.ReadToEndAsync(cancellationToken);
            return Ok(await scores.PreviewImportAsync(csv, cancellationToken));
        }
        catch (ScoutScoreValidationException exception)
        {
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, exception.Message);
        }
        catch (OsmTokenException exception)
        {
            return OsmError(exception, "The CSV could not be previewed because OSM data is unavailable.", MemberAccessDeniedMessage);
        }
    }

    /// <summary>Commits valid CSV rows atomically, skipping Members no longer found in OSM.</summary>
    [EndpointSummary("Commit a score CSV import")]
    [EndpointDescription("Revalidates resolved CSV rows, skips Members not found in OSM, and persists the remaining rows atomically.")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpPost("import")]
    [ProducesResponseType(typeof(ScoutScoreImportResultDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CommitImport(
        [FromBody] CommitScoutScoreImportRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "A valid score import is required.");
        if (!TryGetUserId(out var userId))
            return Error(StatusCodes.Status401Unauthorized, ProgramXConstants.ErrorCodes.Unauthorized, "A valid authenticated identity is required.");
        try
        {
            var result = await scores.CommitImportAsync(request, userId, cancellationToken);
            var location = Url.Action(nameof(GetManagement), values: new { page = 1, pageSize = 15 });
            return Created(location ?? "/api/scouts/scores/manage?page=1&pageSize=15", result);
        }
        catch (ScoutScoreValidationException exception)
        {
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, exception.Message);
        }
        catch (OsmTokenException exception)
        {
            return OsmError(exception, "The CSV could not be committed because OSM data is unavailable.", MemberAccessDeniedMessage);
        }
    }

    /// <summary>Previews scores derived from the OSM attendance register.</summary>
    [EndpointSummary("Preview attendance scores")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpGet("attendance/preview")]
    [ProducesResponseType(typeof(ScoutAttendancePreviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> PreviewAttendance([FromQuery] DateOnly date, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try { return Ok(await scores.PreviewAttendanceAsync(date, cancellationToken)); }
        catch (ScoutScoreValidationException exception) { return Error(400, ProgramXConstants.ErrorCodes.BadRequest, exception.Message); }
        catch (OsmTokenException exception) { return OsmError(exception, "OSM attendance is unavailable for that date.", AttendanceAccessDeniedMessage); }
    }

    /// <summary>Confirms a previously previewed attendance update.</summary>
    [EndpointSummary("Commit attendance scores")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpPost("attendance")]
    [ProducesResponseType(typeof(ScoutScoreImportResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CommitAttendance([FromBody] CommitScoutAttendanceRequest? request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (request is null || string.IsNullOrWhiteSpace(request.Revision))
            return Error(400, ProgramXConstants.ErrorCodes.BadRequest, "A valid attendance preview is required.");
        if (!TryGetUserId(out var userId))
            return Error(401, ProgramXConstants.ErrorCodes.Unauthorized, "A valid authenticated identity is required.");
        try { return Ok(await scores.CommitAttendanceAsync(request, userId, cancellationToken)); }
        catch (ScoutScoreValidationException exception) { return Error(400, ProgramXConstants.ErrorCodes.BadRequest, exception.Message); }
        catch (OsmTokenException exception) { return OsmError(exception, "OSM attendance is unavailable for that date.", AttendanceAccessDeniedMessage); }
    }

    /// <summary>Soft-deletes one active score.</summary>
    [EndpointSummary("Soft-delete a score")]
    [EndpointDescription("Soft-deletes one active score and retains its audit data.")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Error(StatusCodes.Status401Unauthorized, ProgramXConstants.ErrorCodes.Unauthorized, "A valid authenticated identity is required.");
        return await scores.SoftDeleteAsync([id], userId, cancellationToken)
            ? NoContent()
            : Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The score was not found.");
    }

    /// <summary>Soft-deletes selected scores as one management operation.</summary>
    [EndpointSummary("Soft-delete selected scores")]
    [EndpointDescription("Soft-deletes all selected active scores atomically.")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpPost("bulk-delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> BulkDelete(
        [FromBody] DeleteScoutScoresRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Ids is null)
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "Select scores to delete.");
        if (!TryGetUserId(out var userId))
            return Error(StatusCodes.Status401Unauthorized, ProgramXConstants.ErrorCodes.Unauthorized, "A valid authenticated identity is required.");
        try
        {
            return await scores.SoftDeleteAsync(request.Ids, userId, cancellationToken)
                ? NoContent()
                : Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "One or more scores were not found.");
        }
        catch (ScoutScoreValidationException exception)
        {
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, exception.Message);
        }
    }

    /// <summary>Inverts the displayed value of each selected active score.</summary>
    [EndpointSummary("Toggle selected scores' displayed values")]
    [EndpointDescription("Atomically inverts the displayed value of each selected active score.")]
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpPost("toggle-displayed")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ToggleDisplayed(
        [FromBody] ToggleScoutScoresDisplayedRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Ids is null)
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "Select scores to toggle.");
        try
        {
            return await scores.ToggleDisplayedAsync(request.Ids, cancellationToken)
                ? NoContent()
                : Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "One or more scores were not found.");
        }
        catch (ScoutScoreValidationException exception)
        {
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, exception.Message);
        }
    }

    private IActionResult OsmError(OsmTokenException exception, string message)
        => OsmError(exception, message, null);

    private IActionResult OsmError(OsmTokenException exception, string message, string? accessDeniedMessage)
    {
        if (exception.RetryAfter is not null)
            Response.Headers.RetryAfter = exception.RetryAfter;
        logger.LogWarning(
            "Scout score OSM dependency failed. CorrelationId: {CorrelationId}, StatusCode: {StatusCode}, FailureReason: {FailureReason}",
            HttpContext.TraceIdentifier, exception.StatusCode, exception.FailureReason);
        var statusCode = exception.StatusCode is StatusCodes.Status429TooManyRequests or
            StatusCodes.Status502BadGateway or StatusCodes.Status503ServiceUnavailable or
            StatusCodes.Status504GatewayTimeout
            ? exception.StatusCode
            : StatusCodes.Status503ServiceUnavailable;
        var responseMessage = exception.StatusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden
            ? accessDeniedMessage ?? "OSM denied access. An administrator must reconnect OSM and grant the required permissions."
            : exception.FailureReason is not null && accessDeniedMessage is not null
                ? $"{message} OSM diagnostic: {exception.FailureReason}."
                : message;
        return Error(statusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable, responseMessage);
    }

    private const string MemberAccessDeniedMessage =
        "OSM denied Member access. Check that the OSM account has Member access to the configured section and reconnect with section:member:read if needed.";

    private const string AttendanceAccessDeniedMessage =
        "OSM denied access while loading attendance. Check that the OSM account has access to the configured section and reconnect with section:attendance:read if needed.";

    private ObjectResult Error(int status, string code, string message) =>
        ErrorResponseFactory.Create(status, code, message,
            new Dictionary<string, string> { ["correlationId"] = HttpContext.TraceIdentifier });

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
