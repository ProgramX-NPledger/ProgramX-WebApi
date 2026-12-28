using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProgramX.Api.Osm;
using ProgramX.Contract;

namespace ProgramX.Api.Scouts;

public sealed record DashboardExtraResult(
    string Type, string Id, string Kind, UpcomingActivityExtra? Extra, string? CorrelationId);

[ApiController]
[Route("api/scouts/dashboard/extras")]
public sealed class ScoutsDashboardExtrasController(
    IOsmUpcomingClient upcoming, OsmCache cache, IConfiguration configuration,
    IServiceScopeFactory scopes, ILogger<ScoutsDashboardExtrasController> logger) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet]
    [EnableRateLimiting("scouts-dashboard-batch")]
    [Produces("application/x-ndjson")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var correlationId = Guid.TryParse(Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var parsed)
            ? parsed.ToString() : HttpContext.TraceIdentifier;
        using var cacheReads = cache.BeginReadScope();
        IReadOnlyList<UpcomingSummaryItem> summary;
        try
        {
            summary = await upcoming.GetDashboardSummaryAsync(cancellationToken);
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
                Response.Headers.RetryAfter = exception.RetryAfter;
            logger.LogWarning("Dashboard extras listing failed. CorrelationId: {CorrelationId}, StatusCode: {StatusCode}",
                correlationId, exception.StatusCode);
            return ErrorResponseFactory.Create(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable,
                "Activity information is unavailable.", new Dictionary<string, string> { ["correlationId"] = correlationId });
        }

        var section = configuration["Osm:SectionId"] ?? "";
        var jobs = summary.SelectMany(item =>
            (item.Activity.Type == "event"
                ? new[] { "description", "at-home", "files", "badges" }
                : new[] { "description", "at-home", "files" })
            .Select(kind => new Job(item, kind, kind == "files"
                ? $"{section}:files:{item.Activity.Type}:{item.Activity.Id}"
                : $"{section}:dashboard-extra:{item.Activity.Type}:{item.Activity.Id}:{item.Term}:{kind}")))
            .ToArray();
        var cached = await cache.GetReadSnapshotAsync(jobs.Select(job => job.Key).ToArray(), cancellationToken);
        Response.ContentType = "application/x-ndjson";
        Response.Headers["X-Accel-Buffering"] = "no";
        await Response.StartAsync(cancellationToken);
        using var outputGate = new SemaphoreSlim(1, 1);
        async Task WriteResultAsync(DashboardExtraResult result, CancellationToken ct)
        {
            await outputGate.WaitAsync(ct);
            try
            {
                await Response.WriteAsync(JsonSerializer.Serialize(result, JsonOptions) + "\n", ct);
                await Response.Body.FlushAsync(ct);
            }
            finally
            {
                outputGate.Release();
            }
        }
        var missing = new List<int>();
        for (var index = 0; index < jobs.Length; index++)
        {
            var job = jobs[index];
            try
            {
                if (cache.TryGetCachedJson(cached, job.Key, out var json))
                {
                    var extra = job.Kind == "files"
                        ? JsonSerializer.Deserialize<IReadOnlyList<ScoutsSectionFile>>(json) is { } files
                            ? new UpcomingActivityExtra(HasFiles: files.Count > 0) : null
                        : JsonSerializer.Deserialize<UpcomingActivityExtra>(json);
                    if (extra is not null)
                    {
                        await WriteResultAsync(Result(job, extra, null), cancellationToken);
                        continue;
                    }
                }
            }
            catch (JsonException)
            {
                logger.LogWarning("A dashboard extras cache entry contained invalid data.");
            }
            missing.Add(index);
        }

        await Parallel.ForEachAsync(missing, new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = cancellationToken },
            async (index, ct) =>
            {
                var job = jobs[index];
                await using var scope = scopes.CreateAsyncScope();
                var scopedCache = scope.ServiceProvider.GetRequiredService<OsmCache>();
                try
                {
                    UpcomingActivityExtra extra;
                    if (job.Kind == "files")
                    {
                        var files = scope.ServiceProvider.GetRequiredService<OsmSectionFilesClient>();
                        var list = await scopedCache.GetOrLoadAsync(job.Key,
                            token => files.GetActivityFilesAsync(job.Item.Activity.Type, job.Item.Activity.Id, token),
                            _ => true, ct, cached);
                        extra = new UpcomingActivityExtra(HasFiles: list.Count > 0);
                    }
                    else
                    {
                        var live = scope.ServiceProvider.GetRequiredService<OsmUpcomingClient>();
                        extra = await scopedCache.GetOrLoadAsync(job.Key,
                            token => live.GetDashboardExtraAsync(job.Item.Activity.Type, job.Item.Activity.Id, job.Item.Term, job.Kind, token),
                            _ => true, ct, cached);
                    }
                    await WriteResultAsync(Result(job, extra, null), ct);
                }
                catch (OsmTokenException exception)
                {
                    logger.LogWarning("Dashboard activity data failed. CorrelationId: {CorrelationId}, Type: {Type}, Kind: {Kind}, StatusCode: {StatusCode}, Transient: {Transient}",
                        correlationId, job.Item.Activity.Type, job.Kind, exception.StatusCode, exception.Transient);
                    await WriteResultAsync(Result(job, null, correlationId), ct);
                }
            });
        return new EmptyResult();
    }

    private static DashboardExtraResult Result(Job job, UpcomingActivityExtra? extra, string? correlationId) =>
        new(job.Item.Activity.Type, job.Item.Activity.Id, job.Kind, extra, correlationId);

    private sealed record Job(UpcomingSummaryItem Item, string Kind, string Key);
}
