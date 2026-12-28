using Microsoft.EntityFrameworkCore;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Visits;

public interface IPageVisitService
{
    Task RecordAsync(CreatePageVisitRequest request, HttpContext context, CancellationToken cancellationToken);
    Task DeleteExpiredAsync(CancellationToken cancellationToken);
}

public sealed class PageVisitService(ProgramXDbContext db, ClientIpFingerprint fingerprints, TimeProvider clock) : IPageVisitService
{
    public async Task RecordAsync(CreatePageVisitRequest request, HttpContext context, CancellationToken cancellationToken)
    {
        var visit = new PageVisit
        {
            RecordedAt = clock.GetUtcNow(),
            IpFingerprint = fingerprints.Get(context),
            UserAgent = context.Request.Headers.UserAgent.ToString(),
            ReferrerOrigin = request.ReferrerOrigin,
            Page = request.Page,
            QueryString = request.QueryString,
            NavigatedToParentPortal = request.NavigatedToParentPortal,
            StatusCode = request.StatusCode,
            RequestStartedAt = request.RequestStartedAt,
            ResponseCompletedAt = request.ResponseCompletedAt,
            ResponseDurationMs = request.ResponseDurationMs
        };
        db.PageVisits.Add(visit);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var cutoff = clock.GetUtcNow().AddDays(-3);
        while (true)
        {
            var expired = await db.PageVisits.Where(visit => visit.RecordedAt < cutoff)
                .OrderBy(visit => visit.RecordedAt).ThenBy(visit => visit.Id).Take(500).ToListAsync(cancellationToken);
            if (expired.Count == 0)
                return;
            db.PageVisits.RemoveRange(expired);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
