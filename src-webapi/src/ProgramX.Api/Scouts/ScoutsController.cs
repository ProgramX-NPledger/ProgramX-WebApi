using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProgramX.Contract;
using ProgramX.Api.Osm;

namespace ProgramX.Api.Scouts;

[ApiController]
[Route("api/scouts")]
public sealed class ScoutsController(IScoutsOsmClient osm, IOsmUpcomingClient upcoming) : ControllerBase
{
    [HttpGet("upcoming")]
    [EnableRateLimiting("scouts-upcoming")]
    [ProducesResponseType(typeof(IReadOnlyList<UpcomingScoutsActivity>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUpcoming(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            return Ok(await upcoming.GetUpcomingAsync(cancellationToken));
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
                Response.Headers.RetryAfter = exception.RetryAfter;
            return Error(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable, "Upcoming Scouts activities are unavailable.");
        }
    }

    [HttpGet("activities")]
    [ProducesResponseType(typeof(ScoutsActivitiesResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActivities(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, 100)] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
        {
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest,
                "The from date must be before or equal to the to date.");
        }

        var items = await osm.GetActivitiesAsync(from, to, cancellationToken);
        var ordered = items.OrderBy(x => x.Start).ToArray();
        var page = ordered.Skip(offset).Take(limit).ToArray();

        Response.Headers.CacheControl = "no-store";
        return Ok(new ScoutsActivitiesResponse(
            page,
            offset,
            limit,
            offset + page.Length < ordered.Length));
    }

    [HttpGet("activities/{type}/{id}")]
    [ProducesResponseType(typeof(ScoutsActivityDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActivity(
        string type,
        string id,
        CancellationToken cancellationToken)
    {
        if (!IsActivityType(type))
        {
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest,
                "Activity type must be meeting or event.");
        }
        var activity = await osm.GetActivityAsync(type, id, cancellationToken);
        if (activity is null)
        {
            return Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound,
                "The approved activity was not found.");
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(activity);
    }

    [HttpGet("activities/{type}/{id}/attachments/{attachmentId}")]
    public async Task<IActionResult> GetAttachment(
        string type,
        string id,
        string attachmentId,
        CancellationToken cancellationToken)
    {
        if (!IsActivityType(type))
        {
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest,
                "Activity type must be meeting or event.");
        }
        var attachment = await osm.GetAttachmentAsync(type, id, attachmentId, cancellationToken);
        if (attachment is null)
        {
            return Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound,
                "The approved attachment was not found.");
        }

        Response.Headers.CacheControl = "no-store";
        return File(attachment.Content, attachment.ContentType, attachment.FileName);
    }

    [HttpGet("rss")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetRss()
    {
        IReadOnlyCollection<ScoutsRssPostDto> posts =
        [
            new ScoutsRssPostDto("1st Marown Scouts", "Winter badges workshop", new DateTimeOffset(2026, 12, 20, 14, 10, 0, TimeSpan.Zero)),
            new ScoutsRssPostDto("Manx Scouts Events", "Island parade information", new DateTimeOffset(2026, 12, 18, 9, 30, 0, TimeSpan.Zero)),
            new ScoutsRssPostDto("Scouts UK", "First aid resources for groups", new DateTimeOffset(2026, 12, 17, 11, 0, 0, TimeSpan.Zero))
        ];
        Response.Headers.CacheControl = "no-store";
        return Ok(new { items = posts });
    }

    private static bool IsActivityType(string type) =>
        type.Equals("meeting", StringComparison.OrdinalIgnoreCase) ||
        type.Equals("event", StringComparison.OrdinalIgnoreCase);

    private ObjectResult Error(int status, string code, string message) =>
        ErrorResponseFactory.Create(status, code, message,
            new Dictionary<string, string> { ["correlationId"] = HttpContext.TraceIdentifier });
}
