using Microsoft.EntityFrameworkCore;
using ProgramX.Api.ScoutScores;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Visits;

public interface IScoutRequestsService
{
    Task<ScoutRequestSummaryDto?> GetSummaryAsync(string? termId, CancellationToken cancellationToken);
    Task<ScoutRequestPageDto?> GetPageAsync(ScoutRequestQuery query, CancellationToken cancellationToken);
}

public sealed class ScoutRequestsService(
    ProgramXDbContext db, IOsmScoreDirectoryClient osm, TimeProvider clock) : IScoutRequestsService
{
    public const int PageSize = 20;
    public const string NoValue = "(none)";
    public static readonly string[] SortColumns =
        ["recordedAt", "page", "username", "source", "type", "parentPortal", "referrer", "statusCode", "durationMs", "browser"];

    public async Task<ScoutRequestSummaryDto?> GetSummaryAsync(string? termId, CancellationToken cancellationToken)
    {
        var term = await FindTermAsync(termId, cancellationToken);
        if (term is null)
            return null;

        var zone = Zone();
        var visits = await TermVisits(term, zone)
            .Select(visit => new { visit.RecordedAt, visit.NavigatedToParentPortal, visit.Source, visit.SourceType })
            .ToListAsync(cancellationToken);
        var byDay = visits.ToLookup(visit => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(visit.RecordedAt, zone).DateTime));
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);
        var days = new List<ScoutRequestDayDto>();
        for (var date = term.StartDate; date <= term.EndDate && date <= today; date = date.AddDays(1))
            days.Add(new ScoutRequestDayDto(date,
                byDay[date].Count(visit => !visit.NavigatedToParentPortal),
                byDay[date].Count(visit => visit.NavigatedToParentPortal)));

        // Parent Portal reports repeat the current page's query, so they are not counted as another request from that source.
        var sources = visits.Where(visit => !visit.NavigatedToParentPortal)
            .GroupBy(visit => (visit.Source, visit.SourceType))
            .Select(group => new ScoutRequestSourceDto(group.Key.Source, group.Key.SourceType, group.Count()))
            .OrderBy(source => source.Source, StringComparer.Ordinal)
            .ThenBy(source => source.Type, StringComparer.Ordinal)
            .ToArray();

        return new ScoutRequestSummaryDto(term.StartDate, term.EndDate, days, sources);
    }

    public async Task<ScoutRequestPageDto?> GetPageAsync(ScoutRequestQuery query, CancellationToken cancellationToken)
    {
        var term = await FindTermAsync(query.TermId, cancellationToken);
        if (term is null)
            return null;

        var zone = Zone();
        var visits = TermVisits(term, zone);
        if (query.Date is { } date)
        {
            var from = StartOfDay(date, zone);
            var to = StartOfDay(date.AddDays(1), zone);
            visits = visits.Where(visit => visit.RecordedAt >= from && visit.RecordedAt < to);
        }
        if (!string.IsNullOrWhiteSpace(query.PagePath))
            visits = visits.Where(visit => visit.Page.Contains(query.PagePath));
        if (!string.IsNullOrWhiteSpace(query.Username))
            visits = visits.Where(visit => visit.Username != null && visit.Username.Contains(query.Username));
        if (!string.IsNullOrEmpty(query.Source))
        {
            var source = query.Source == NoValue ? null : query.Source;
            visits = visits.Where(visit => visit.Source == source);
        }
        if (!string.IsNullOrEmpty(query.Type))
        {
            var type = query.Type == NoValue ? null : query.Type;
            visits = visits.Where(visit => visit.SourceType == type);
        }
        if (query.ParentPortal is { } parentPortal)
            visits = visits.Where(visit => visit.NavigatedToParentPortal == parentPortal);
        if (!string.IsNullOrWhiteSpace(query.Referrer))
            visits = visits.Where(visit => visit.ReferrerOrigin != null && visit.ReferrerOrigin.Contains(query.Referrer));
        if (query.StatusCode is { } status)
            visits = visits.Where(visit => visit.StatusCode == status);
        if (query.MinimumDurationMs is { } duration)
            visits = visits.Where(visit => visit.ResponseDurationMs >= duration);
        if (!string.IsNullOrWhiteSpace(query.Browser))
            visits = visits.Where(visit => visit.UserAgent.Contains(query.Browser));

        var total = await visits.CountAsync(cancellationToken);
        var page = Math.Clamp(query.Page, 1, Math.Max(1, (total + PageSize - 1) / PageSize));
        var items = await Sort(visits, query.SortBy, query.SortDirection == "desc")
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(visit => new ScoutRequestItemDto(visit.Id, visit.RecordedAt, visit.Page, visit.Username, visit.Source,
                visit.SourceType, visit.NavigatedToParentPortal, visit.ReferrerOrigin, visit.StatusCode,
                visit.ResponseDurationMs, visit.UserAgent))
            .ToListAsync(cancellationToken);
        return new ScoutRequestPageDto(items, page, PageSize, total);
    }

    private static IQueryable<PageVisit> Sort(IQueryable<PageVisit> visits, string sortBy, bool descending)
    {
        IOrderedQueryable<PageVisit> Order<TKey>(System.Linq.Expressions.Expression<Func<PageVisit, TKey>> key) =>
            descending ? visits.OrderByDescending(key) : visits.OrderBy(key);

        var ordered = sortBy switch
        {
            "page" => Order(visit => visit.Page),
            "username" => Order(visit => visit.Username),
            "source" => Order(visit => visit.Source),
            "type" => Order(visit => visit.SourceType),
            "parentPortal" => Order(visit => visit.NavigatedToParentPortal),
            "referrer" => Order(visit => visit.ReferrerOrigin),
            "statusCode" => Order(visit => visit.StatusCode),
            "durationMs" => Order(visit => visit.ResponseDurationMs),
            "browser" => Order(visit => visit.UserAgent),
            _ => Order(visit => visit.RecordedAt)
        };
        return ordered.ThenByDescending(visit => visit.Id);
    }

    private IQueryable<PageVisit> TermVisits(OsmScoreTerm term, TimeZoneInfo zone)
    {
        var from = StartOfDay(term.StartDate, zone);
        var to = StartOfDay(term.EndDate.AddDays(1), zone);
        return db.PageVisits.AsNoTracking().Where(visit =>
            visit.RecordedAt >= from && visit.RecordedAt < to &&
            (visit.Page.StartsWith("/scouts/") || visit.Page == "/scout-scores" || visit.Page.StartsWith("/scout-scores/") ||
             (visit.Page == "/" && visit.QueryString.Contains("service=1stmarown-scouts"))));
    }

    private async Task<OsmScoreTerm?> FindTermAsync(string? termId, CancellationToken cancellationToken)
    {
        var terms = await osm.GetTermsAsync(cancellationToken);
        return terms.FirstOrDefault(term => term.Id == termId);
    }

    private static TimeZoneInfo Zone() => TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

    private static DateTimeOffset StartOfDay(DateOnly date, TimeZoneInfo zone) =>
        new(TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), zone), TimeSpan.Zero);
}
