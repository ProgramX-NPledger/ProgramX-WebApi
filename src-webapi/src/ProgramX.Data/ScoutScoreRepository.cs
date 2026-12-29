using Microsoft.EntityFrameworkCore;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Data;

public sealed class ScoutScoreRepository(ProgramXDbContext db) : IScoutScoreRepository
{
    public async Task<IReadOnlyList<ScoutScore>> GetPublicByTermAsync(string termId, CancellationToken cancellationToken) =>
        await db.ScoutScores.AsNoTracking()
            .Where(score => !score.IsDeleted && score.Displayed && score.TermId == termId)
            .OrderBy(score => score.ScoreDate)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ScoutScore>> GetActiveByTermAsync(string termId, CancellationToken cancellationToken) =>
        await db.ScoutScores.AsNoTracking()
            .Where(score => !score.IsDeleted && score.TermId == termId)
            .OrderBy(score => score.ScoreDate)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DateOnly>> GetNonDisplayedDatesByTermAsync(string termId, CancellationToken cancellationToken) =>
        await db.ScoutScores.AsNoTracking()
            .Where(score => !score.IsDeleted && !score.Displayed && score.TermId == termId)
            .Select(score => score.ScoreDate)
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<ScoutScoreManagementPage> GetManagementPageAsync(
        ScoutScoreManagementQuery request, CancellationToken cancellationToken)
    {
        var query =
            from score in db.ScoutScores.AsNoTracking()
            join account in db.Users.AsNoTracking() on score.EnteredByUserId equals account.Id into accounts
            from account in accounts.DefaultIfEmpty()
            where !score.IsDeleted
            select new { Score = score, EnteredBy = account == null ? string.Empty : account.UserName ?? string.Empty };

        if (!string.IsNullOrWhiteSpace(request.TermId))
            query = query.Where(item => item.Score.TermId == request.TermId);
        if (request.ScoreValue.HasValue)
            query = query.Where(item => item.Score.ScoreValue == request.ScoreValue.Value);
        if (!string.IsNullOrWhiteSpace(request.ReasonId))
            query = query.Where(item => item.Score.ReasonId == request.ReasonId);
        if (!string.IsNullOrWhiteSpace(request.EnteredBy))
            query = query.Where(item => item.EnteredBy.Contains(request.EnteredBy));

        var totalCount = await query.CountAsync(cancellationToken);
        query = (request.SortBy, request.Descending) switch
        {
            ("enteredAt", false) => query.OrderBy(item => item.Score.EnteredAt),
            ("enteredAt", true) => query.OrderByDescending(item => item.Score.EnteredAt),
            ("scoreDate", false) => query.OrderBy(item => item.Score.ScoreDate),
            ("scoreDate", true) => query.OrderByDescending(item => item.Score.ScoreDate),
            ("score", false) => query.OrderBy(item => item.Score.ScoreValue),
            ("score", true) => query.OrderByDescending(item => item.Score.ScoreValue),
            ("reason", false) => query.OrderBy(item => item.Score.ReasonName),
            ("reason", true) => query.OrderByDescending(item => item.Score.ReasonName),
            ("displayed", false) => query.OrderBy(item => item.Score.Displayed),
            ("displayed", true) => query.OrderByDescending(item => item.Score.Displayed),
            ("enteredBy", false) => query.OrderBy(item => item.EnteredBy),
            ("enteredBy", true) => query.OrderByDescending(item => item.EnteredBy),
            ("term", false) => query.OrderBy(item => item.Score.TermName),
            ("term", true) => query.OrderByDescending(item => item.Score.TermName),
            _ => query.OrderByDescending(item => item.Score.ScoreDate)
        };

        var items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(item => new ScoutScoreManagementRecord(item.Score, item.EnteredBy))
            .ToListAsync(cancellationToken);

        return new ScoutScoreManagementPage(items, request.Page, request.PageSize, totalCount);
    }

    public async Task<ScoutScoreManagementRecord?> GetManagementByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await (from score in db.ScoutScores.AsNoTracking()
               join account in db.Users.AsNoTracking() on score.EnteredByUserId equals account.Id into accounts
               from account in accounts.DefaultIfEmpty()
               where score.Id == id && !score.IsDeleted
               select new ScoutScoreManagementRecord(score, account == null ? string.Empty : account.UserName ?? string.Empty))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task AddAsync(ScoutScore score, CancellationToken cancellationToken)
    {
        db.ScoutScores.Add(score);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddRangeAsync(IReadOnlyCollection<ScoutScore> scores, CancellationToken cancellationToken)
    {
        db.ScoutScores.AddRange(scores);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> SoftDeleteAsync(
        IReadOnlyCollection<Guid> ids, Guid deletedByUserId, DateTimeOffset deletedAt, CancellationToken cancellationToken)
    {
        var scores = await db.ScoutScores
            .Where(score => ids.Contains(score.Id) && !score.IsDeleted)
            .ToListAsync(cancellationToken);
        if (scores.Count != ids.Count)
            return 0;
        foreach (var score in scores)
        {
            score.IsDeleted = true;
            score.DeletedAt = deletedAt;
            score.DeletedByUserId = deletedByUserId;
        }
        await db.SaveChangesAsync(cancellationToken);
        return scores.Count;
    }
}
