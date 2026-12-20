using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using ProgramX.Contract;
using ProgramX.Domain.Scouts;
using ProgramX.Platform.Feeds;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/scouts")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Scouts)]
public sealed class ScoutsController : ControllerBase
{
    private readonly ScoutsActivityService _activities;
    private readonly IFeedService _feeds;
    private readonly string _parentPortalUrl;

    public ScoutsController(ScoutsActivityService activities, IFeedService feeds, IOptions<OsmOptions> options)
    {
        _activities = activities;
        _feeds = feeds;
        _parentPortalUrl = options.Value.ParentPortalUrl;
    }

    [HttpGet("activities")]
    public async Task<IActionResult> List(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = ScoutsActivityService.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        return await Guarded(async () =>
        {
            var page = await _activities.ListAsync(new ScoutsActivityQuery(from, to, offset, limit), cancellationToken);
            return Ok(new ScoutsActivityPageDto(page.Items.Select(ToDto).ToList(), page.Offset, page.Limit, page.HasMore));
        });
    }

    [HttpGet("activities/{type}/{id}")]
    public async Task<IActionResult> Get(string type, string id, CancellationToken cancellationToken)
    {
        return await Guarded(async () =>
        {
            var activity = await _activities.GetAsync(type, id, cancellationToken);
            return activity is null ? NotFoundResult() : Ok(ToDto(activity));
        });
    }

    [HttpGet("activities/{type}/{id}/attachments/{attachmentId}")]
    public async Task<IActionResult> Download(string type, string id, string attachmentId, CancellationToken cancellationToken)
    {
        return await Guarded(async () =>
        {
            var file = await _activities.OpenAttachmentAsync(type, id, attachmentId, cancellationToken);
            if (file is null)
            {
                return NotFoundResult();
            }

            Response.RegisterForDisposeAsync(file);
            Response.Headers.XContentTypeOptions = "nosniff";
            Response.Headers.CacheControl = "no-store";
            Response.Headers.ContentDisposition = new System.Net.Mime.ContentDisposition { DispositionType = "attachment", FileName = file.FileName }.ToString();
            return new FileStreamResult(file.Content, file.ContentType);
        }, noStore: false);
    }

    [HttpGet("feeds")]
    public async Task<IActionResult> Feeds(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await _feeds.GetLatestAsync(cancellationToken);
        return Ok(new ScoutsFeedsResponse(
            result.Items.Select(x => new ScoutsFeedItemDto(x.Title, x.Url, x.PublishedAt, x.Summary, x.Source, x.PillColour)).ToList(),
            result.UnavailableSources));
    }

    private async Task<IActionResult> Guarded(Func<Task<IActionResult>> action, bool noStore = true)
    {
        if (noStore)
        {
            Response.Headers.CacheControl = "no-store";
        }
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

    private ObjectResult NotFoundResult() =>
        ErrorResponseFactory.Create(404, ProgramXConstants.ErrorCodes.NotFound, "The requested item was not found.", HttpContext.CorrelationDetails());

    private ScoutsActivityDto ToDto(ScoutsActivity x) => new(
        x.Id, x.Type, x.Title, x.Description, x.StartsAt, x.EndsAt, x.BackgroundColor, x.LocationAvailable,
        x.KitListName, x.ConfirmationDeadline, x.NeedsHelpers, x.AtHomeEnabled,
        x.Attachments.Select(a => new ScoutsAttachmentDto(a.Id, a.Name, a.ContentType, a.SizeBytes)).ToList(),
        _parentPortalUrl);
}
