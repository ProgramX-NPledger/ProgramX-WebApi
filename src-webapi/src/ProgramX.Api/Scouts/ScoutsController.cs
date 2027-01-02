using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProgramX.Contract;
using ProgramX.Api.Osm;

namespace ProgramX.Api.Scouts;

/// <summary>Identifies an upcoming activity with attached files.</summary>
public sealed record UpcomingActivityWithFiles(string Type, string Id);

/// <summary>At-home availability for an upcoming activity; null indicates an unknown status.</summary>
public sealed record UpcomingActivityAtHome(string Type, string Id, bool? Enabled);

[ApiController]
[Route("api/scouts")]
public sealed class ScoutsController(IScoutsOsmClient osm, IOsmUpcomingClient upcoming, IScoutsPostsClient posts,
    IOsmSectionFilesClient files, ILogger<ScoutsController> logger) : ControllerBase
{
    /// <summary>Returns a lightweight list of upcoming dashboard activities.</summary>
    [HttpGet("dashboard")]
    [EnableRateLimiting("scouts-upcoming")]
    [ProducesResponseType(typeof(IReadOnlyList<UpcomingScoutsActivity>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            return Ok(await upcoming.GetDashboardAsync(cancellationToken));
        }
        catch (OsmTokenException exception)
        {
            logger.LogWarning("Dashboard activity listing failed. CorrelationId: {CorrelationId}, StatusCode: {StatusCode}",
                HttpContext.TraceIdentifier, exception.StatusCode);
            return Error(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable, "Upcoming Scouts activities are unavailable.");
        }
    }

    /// <summary>Returns one piece of additional data for an upcoming activity.</summary>
    [HttpGet("dashboard/{type}/{id}/{kind}")]
    [EnableRateLimiting("scouts-dashboard-extras")]
    [ProducesResponseType(typeof(UpcomingActivityExtra), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDashboardExtra(string type, string id, string kind,
        [FromServices] OsmCache cache, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        using var cacheReads = cache.BeginReadScope();
        if (!IsValidUpcoming(type, id) || kind is not ("description" or "at-home" or "badges" or "files") ||
            (kind == "badges" && type != "event"))
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "Invalid activity or data type.");
        var correlationId = Guid.TryParse(Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var parsed)
            ? parsed.ToString() : HttpContext.TraceIdentifier;
        using var scope = logger.BeginScope(new Dictionary<string, object> { ["DashboardCorrelationId"] = correlationId });
        try
        {
            UpcomingActivityExtra? result;
            if (kind == "files")
            {
                if (!(await upcoming.GetDashboardAsync(cancellationToken)).Any(item => item.Type == type && item.Id == id))
                    return Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The upcoming activity was not found.");
                result = new UpcomingActivityExtra(HasFiles: (await files.GetActivityFilesAsync(type, id, cancellationToken)).Count > 0);
            }
            else
                result = await upcoming.GetDashboardExtraAsync(type, id, kind, cancellationToken);
            return result is null
                ? Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The upcoming activity was not found.")
                : Ok(result);
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
                Response.Headers.RetryAfter = exception.RetryAfter;
            logger.LogWarning("Dashboard activity data failed. CorrelationId: {CorrelationId}, Type: {Type}, Kind: {Kind}, StatusCode: {StatusCode}, Transient: {Transient}",
                correlationId, type, kind, exception.StatusCode, exception.Transient);
            return ErrorResponseFactory.Create(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable,
                "Activity information is unavailable.", new Dictionary<string, string> { ["correlationId"] = correlationId });
        }
    }

    [HttpGet("files")]
    [EnableRateLimiting("scouts-files")]
    [ProducesResponseType(typeof(IReadOnlyList<ScoutsSectionFile>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFiles(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            return Ok(await files.GetFilesAsync(cancellationToken));
        }
        catch (OsmTokenException exception)
        {
            return FilesError(exception);
        }
    }

    [HttpGet("files/{id}")]
    [EnableRateLimiting("scouts-files")]
    public async Task<IActionResult> GetFile(string id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        try
        {
            var file = await files.GetFileAsync(id, cancellationToken);
            return file is null
                ? Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The file was not found.")
                : File(file.Content, "application/octet-stream", file.Name);
        }
        catch (OsmTokenException exception)
        {
            return FilesError(exception);
        }
    }

    private ObjectResult FilesError(OsmTokenException exception)
    {
        if (exception.RetryAfter is not null)
            Response.Headers.RetryAfter = exception.RetryAfter;
        if (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
            return Error(exception.StatusCode, ProgramXConstants.ErrorCodes.BadRequest, "This file exceeds the download size limit.");
        return Error(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable, "Scouts files are unavailable.");
    }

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

    [HttpGet("upcoming/{type}/{id}")]
    [EnableRateLimiting("scouts-upcoming")]
    [ProducesResponseType(typeof(UpcomingScoutsActivityDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUpcomingDetail(string type, string id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if ((type != "meeting" && type != "event") || string.IsNullOrEmpty(id) ||
            id.Length > 20 || !id.All(char.IsAsciiDigit))
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "Invalid activity type or ID.");
        try
        {
            var detail = await upcoming.GetDetailAsync(type, id, cancellationToken);
            return detail is null
                ? Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The upcoming activity was not found.")
                : Ok(detail);
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
                Response.Headers.RetryAfter = exception.RetryAfter;
            return Error(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable, "Scouts activity details are unavailable.");
        }
    }

    /// <summary>Returns leader-only schedule notes for an upcoming meeting.</summary>
    [Authorize(Policy = ProgramXConstants.ScoutingRole)]
    [HttpGet("upcoming/meeting/{id}/schedule")]
    [EnableRateLimiting("scouts-upcoming")]
    [EndpointSummary("Get an upcoming meeting's leader schedule")]
    [ProducesResponseType(typeof(UpcomingMeetingSchedule), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMeetingSchedule(string id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!IsValidUpcoming("meeting", id))
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "Invalid meeting ID.");
        try
        {
            var schedule = await upcoming.GetMeetingScheduleAsync(id, cancellationToken);
            return schedule is null
                ? Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The upcoming meeting was not found.")
                : Ok(schedule);
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
                Response.Headers.RetryAfter = exception.RetryAfter;
            logger.LogWarning("Meeting schedule failed. CorrelationId: {CorrelationId}, StatusCode: {StatusCode}",
                HttpContext.TraceIdentifier, exception.StatusCode);
            return Error(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable, "Meeting schedule is unavailable.");
        }
    }

    [HttpGet("upcoming/at-home")]
    [EnableRateLimiting("scouts-upcoming")]
    [ProducesResponseType(typeof(IReadOnlyList<UpcomingActivityAtHome>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUpcomingAtHome(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var activities = await upcoming.GetUpcomingWithAtHomeAsync(cancellationToken);
            return Ok(activities.Select(activity => new UpcomingActivityAtHome(activity.Type, activity.Id, activity.AtHomeEnabled)).ToArray());
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
                Response.Headers.RetryAfter = exception.RetryAfter;
            return Error(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable, "At-home availability is unavailable.");
        }
    }

    [HttpGet("upcoming/files")]
    [EnableRateLimiting("scouts-files")]
    [ProducesResponseType(typeof(IReadOnlyList<UpcomingActivityWithFiles>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUpcomingActivitiesWithFiles(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var activities = await upcoming.GetUpcomingForFilesAsync(cancellationToken);
            var result = new List<UpcomingActivityWithFiles>();
            foreach (var activity in activities)
                if ((await files.GetActivityFilesAsync(activity.Type, activity.Id, cancellationToken)).Count > 0)
                    result.Add(new UpcomingActivityWithFiles(activity.Type, activity.Id));
            return Ok(result);
        }
        catch (OsmTokenException exception)
        {
            return FilesError(exception);
        }
    }

    [HttpGet("upcoming/{type}/{id}/files")]
    [EnableRateLimiting("scouts-files")]
    [ProducesResponseType(typeof(IReadOnlyList<ScoutsSectionFile>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUpcomingFiles(string type, string id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!IsValidUpcoming(type, id))
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "Invalid activity type or ID.");
        try
        {
            if (await upcoming.FindUpcomingAsync(type, id, cancellationToken) is null)
                return Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The upcoming activity was not found.");
            return Ok(await files.GetActivityFilesAsync(type, id, cancellationToken));
        }
        catch (OsmTokenException exception)
        {
            return FilesError(exception);
        }
    }

    [HttpGet("upcoming/{type}/{id}/files/{fileId}")]
    [EnableRateLimiting("scouts-files")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUpcomingFile(string type, string id, string fileId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        if (!IsValidUpcoming(type, id) || !long.TryParse(fileId, out var number) || number <= 0 ||
            fileId != number.ToString(System.Globalization.CultureInfo.InvariantCulture))
            return Error(StatusCodes.Status400BadRequest, ProgramXConstants.ErrorCodes.BadRequest, "Invalid activity or file ID.");
        try
        {
            if (await upcoming.FindUpcomingForDownloadAsync(type, id, cancellationToken) is null)
                return Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The upcoming activity was not found.");
            var file = await files.GetActivityFileAsync(type, id, fileId, cancellationToken);
            return file is null
                ? Error(StatusCodes.Status404NotFound, ProgramXConstants.ErrorCodes.NotFound, "The file was not found.")
                : File(file.Content, "application/octet-stream", file.Name);
        }
        catch (OsmTokenException exception)
        {
            return FilesError(exception);
        }
    }

    private static bool IsValidUpcoming(string type, string id) =>
        (type == "meeting" || type == "event") && !string.IsNullOrEmpty(id) && id.Length <= 20 && id.All(char.IsAsciiDigit);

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
    [ProducesResponseType(typeof(ScoutsRssResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetRss(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await posts.GetRecentAsync(cancellationToken);
        if (result.AllSourcesUnavailable)
            return Error(StatusCodes.Status503ServiceUnavailable, ProgramXConstants.ErrorCodes.ServiceUnavailable, "Recent posts are unavailable.");
        return Ok(result.Response);
    }

    private static bool IsActivityType(string type) =>
        type.Equals("meeting", StringComparison.OrdinalIgnoreCase) ||
        type.Equals("event", StringComparison.OrdinalIgnoreCase);

    private ObjectResult Error(int status, string code, string message) =>
        ErrorResponseFactory.Create(status, code, message,
            new Dictionary<string, string> { ["correlationId"] = HttpContext.TraceIdentifier });
}
