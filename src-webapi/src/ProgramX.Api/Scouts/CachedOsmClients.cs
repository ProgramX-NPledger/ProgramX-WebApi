using ProgramX.Api.Osm;

namespace ProgramX.Api.Scouts;

public sealed class CachedOsmUpcomingClient(OsmUpcomingClient live, OsmCache cache, IConfiguration configuration, TimeProvider clock) : IOsmUpcomingClient
{
    private string Prefix => configuration["Osm:SectionId"] ?? "";
    private DateOnly Today => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), "Europe/London").DateTime);

    public async Task<IReadOnlyList<UpcomingSummaryItem>> GetDashboardSummaryAsync(CancellationToken cancellationToken) =>
        (await cache.GetOrLoadAsync($"{Prefix}:dashboard-summary", live.GetDashboardSummaryAsync, _ => true, cancellationToken))
            .Where(item => item.Activity.Date >= Today).ToArray();

    public async Task<IReadOnlyList<UpcomingScoutsActivity>> GetDashboardAsync(CancellationToken cancellationToken) =>
        (await GetDashboardSummaryAsync(cancellationToken)).Select(item => item.Activity).ToArray();

    public async Task<UpcomingActivityExtra?> GetDashboardExtraAsync(string type, string id, string kind, CancellationToken cancellationToken)
    {
        using var cacheReads = cache.BeginReadScope();
        var item = (await GetDashboardSummaryAsync(cancellationToken)).FirstOrDefault(x => x.Activity.Type == type && x.Activity.Id == id);
        if (item is null)
            return null;
        return await cache.GetOrLoadAsync($"{Prefix}:dashboard-extra:{type}:{id}:{item.Term}:{kind}",
            ct => live.GetDashboardExtraAsync(type, id, item.Term, kind, ct), _ => true, cancellationToken);
    }

    public async Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingAsync(CancellationToken cancellationToken) =>
        Current(await cache.GetOrLoadAsync($"{Prefix}:upcoming-with-descriptions", live.GetUpcomingAsync,
            activities => activities.All(item => !item.DescriptionUnavailable && (item.Type != "event" || item.Badges is not null)), cancellationToken));

    public async Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingForFilesAsync(CancellationToken cancellationToken) =>
        Current(await cache.GetOrLoadAsync($"{Prefix}:upcoming-files", live.GetUpcomingForFilesAsync, _ => true, cancellationToken));

    public async Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingWithAtHomeAsync(CancellationToken cancellationToken) =>
        Current(await cache.GetOrLoadAsync($"{Prefix}:upcoming-at-home", live.GetUpcomingWithAtHomeAsync, _ => true, cancellationToken));

    public async Task<UpcomingScoutsActivityDetail?> GetDetailAsync(string type, string id, CancellationToken cancellationToken)
    {
        var detail = await cache.GetOrLoadAsync($"{Prefix}:detail-v2:{type}:{id}", ct => live.GetDetailAsync(type, id, ct),
            detail => detail is not null && !detail.AtHomeUnavailable &&
                (detail.Activity.Type != "event" || detail.Activity.Badges is not null), cancellationToken);
        return detail?.Activity.Date < Today ? null : detail;
    }

    public async Task<UpcomingMeetingSchedule?> GetMeetingScheduleAsync(string id, CancellationToken cancellationToken)
    {
        var item = (await GetDashboardSummaryAsync(cancellationToken))
            .FirstOrDefault(x => x.Activity.Type == "meeting" && x.Activity.Id == id);
        return item is null ? null : await live.GetMeetingScheduleAsync(id, item.Term, cancellationToken);
    }

    private IReadOnlyList<UpcomingScoutsActivity> Current(IReadOnlyList<UpcomingScoutsActivity> activities)
    {
        var today = Today;
        return activities.Where(item => item.Date >= today).ToArray();
    }

    public async Task<UpcomingScoutsActivity?> FindUpcomingAsync(string type, string id, CancellationToken cancellationToken) =>
        (await GetUpcomingForFilesAsync(cancellationToken)).FirstOrDefault(item => item.Type == type && item.Id == id);

    public Task<UpcomingScoutsActivity?> FindUpcomingForDownloadAsync(string type, string id, CancellationToken cancellationToken) =>
        live.FindUpcomingAsync(type, id, cancellationToken);
}

public sealed class CachedOsmSectionFilesClient(OsmSectionFilesClient live, OsmCache cache, IConfiguration configuration) : IOsmSectionFilesClient
{
    private string Prefix => $"{configuration["Osm:SectionId"]}:files";

    public Task<IReadOnlyList<ScoutsSectionFile>> GetFilesAsync(CancellationToken cancellationToken) =>
        cache.GetOrLoadAsync($"{Prefix}:section", live.GetFilesAsync, _ => true, cancellationToken);

    public Task<IReadOnlyList<ScoutsSectionFile>> GetActivityFilesAsync(string type, string id, CancellationToken cancellationToken) =>
        cache.GetOrLoadAsync($"{Prefix}:{type}:{id}", ct => live.GetActivityFilesAsync(type, id, ct), _ => true, cancellationToken);

    public Task<ScoutsSectionDownload?> GetFileAsync(string id, CancellationToken cancellationToken) =>
        live.GetFileAsync(id, cancellationToken);

    public Task<ScoutsSectionDownload?> GetActivityFileAsync(string type, string id, string fileId, CancellationToken cancellationToken) =>
        live.GetActivityFileAsync(type, id, fileId, cancellationToken);
}
