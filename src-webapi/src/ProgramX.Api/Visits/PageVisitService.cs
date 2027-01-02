using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Visits;

public interface IPageVisitService
{
    Task RecordAsync(CreatePageVisitRequest request, HttpContext context, CancellationToken cancellationToken);
    Task ApplyRetentionAsync(CancellationToken cancellationToken);
}

public sealed class PageVisitService(ProgramXDbContext db, ClientIpFingerprint fingerprints, TimeProvider clock) : IPageVisitService
{
    public async Task RecordAsync(CreatePageVisitRequest request, HttpContext context, CancellationToken cancellationToken)
    {
        var visit = new PageVisit
        {
            RecordedAt = clock.GetUtcNow(),
            IpFingerprint = fingerprints.Get(context),
            Username = context.User.Identity?.IsAuthenticated == true ? context.User.Identity.Name : null,
            UserAgent = context.Request.Headers.UserAgent.ToString(),
            ReferrerOrigin = request.ReferrerOrigin,
            Page = request.Page,
            QueryString = request.QueryString,
            Source = QueryValue(request.QueryString, "src"),
            SourceType = QueryValue(request.QueryString, "typ"),
            NavigatedToParentPortal = request.NavigatedToParentPortal,
            StatusCode = request.StatusCode,
            RequestStartedAt = request.RequestStartedAt,
            ResponseCompletedAt = request.ResponseCompletedAt,
            ResponseDurationMs = request.ResponseDurationMs
        };
        db.PageVisits.Add(visit);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ApplyRetentionAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var deleteBefore = now.AddMonths(-12);
        while (true)
        {
            var expired = await db.PageVisits.Where(visit => visit.RecordedAt < deleteBefore)
                .OrderBy(visit => visit.RecordedAt).ThenBy(visit => visit.Id).Take(500).ToListAsync(cancellationToken);
            if (expired.Count == 0)
                break;
            db.PageVisits.RemoveRange(expired);
            await db.SaveChangesAsync(cancellationToken);
        }

        var anonymiseBefore = now.AddDays(-3);
        while (true)
        {
            var visits = await db.PageVisits.Where(visit => !visit.IsAnonymised && visit.RecordedAt < anonymiseBefore)
                .OrderBy(visit => visit.RecordedAt).ThenBy(visit => visit.Id).Take(500).ToListAsync(cancellationToken);
            if (visits.Count == 0)
                return;
            foreach (var visit in visits)
            {
                visit.IpFingerprint = null;
                visit.UserAgent = "";
                visit.QueryString = RetainedQuery(visit.QueryString);
                visit.IsAnonymised = true;
            }
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static string? QueryValue(string query, string name)
    {
        var value = QueryHelpers.ParseQuery(query).GetValueOrDefault(name).FirstOrDefault()?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(value) ? null : value[..Math.Min(value.Length, 100)];
    }

    // Only the parameters needed for Scout request reporting survive anonymisation.
    private static string RetainedQuery(string query)
    {
        var retained = QueryString.Empty;
        var parsed = QueryHelpers.ParseQuery(query);
        foreach (var name in new[] { "service", "app", "src", "typ" })
            if (parsed.TryGetValue(name, out var values))
                retained = retained.Add(name, values.FirstOrDefault() ?? "");
        return retained.Value ?? "";
    }
}
