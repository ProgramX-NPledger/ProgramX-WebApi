using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProgramX.Api.Osm;
using ProgramX.Contract;

namespace ProgramX.Api.Visits;

/// <summary>Scout page request reporting for users with the scouting role.</summary>
[ApiController]
[Route("api/scouts/requests")]
[Authorize(Policy = ProgramXConstants.ScoutingRole)]
public sealed class ScoutRequestsController(
    IScoutRequestsService requests, ILogger<ScoutRequestsController> logger) : ControllerBase
{
    [EndpointSummary("Get Scout request charts")]
    [EndpointDescription("Returns daily visit and Parent Portal counts, and visit counts by src and typ, for an OSM term.")]
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ScoutRequestSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetSummary([FromQuery] string? termId, CancellationToken cancellationToken) =>
        RespondAsync(() => requests.GetSummaryAsync(termId, cancellationToken));

    [EndpointSummary("List Scout requests")]
    [EndpointDescription("Returns 20 recorded Scout page requests per page for an OSM term, with sorting and filters.")]
    [HttpGet]
    [ProducesResponseType(typeof(ScoutRequestPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPage([FromQuery] ScoutRequestQuery query, CancellationToken cancellationToken)
    {
        if (!ScoutRequestsService.SortColumns.Contains(query.SortBy) || query.SortDirection is not ("asc" or "desc"))
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "The sort order is not supported.");
        return await RespondAsync(() => requests.GetPageAsync(query, cancellationToken));
    }

    private async Task<IActionResult> RespondAsync<T>(Func<Task<T?>> load) where T : class
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var result = await load();
            return result is null
                ? Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The term was not found.")
                : Ok(result);
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
                Response.Headers.RetryAfter = exception.RetryAfter;
            logger.LogWarning(
                "Scout request term lookup failed. CorrelationId: {CorrelationId}, StatusCode: {StatusCode}, FailureReason: {FailureReason}",
                HttpContext.TraceIdentifier, exception.StatusCode, exception.FailureReason);
            return Error(StatusCodes.Status503ServiceUnavailable, ProgramXConstants.ErrorCodes.ServiceUnavailable, "Term data is unavailable.");
        }
    }

    private ObjectResult Error(int status, string code, string message) =>
        ErrorResponseFactory.Create(status, code, message,
            new Dictionary<string, string> { ["correlationId"] = HttpContext.TraceIdentifier });
}
