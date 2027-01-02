using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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

    public async Task<IReadOnlySet<string>> GetAttendanceMemberIdsAsync(DateOnly date, CancellationToken cancellationToken) =>
        (await db.ScoutScores.AsNoTracking()
            .Where(score => !score.IsDeleted && score.ScoreDate == date &&
                (score.ReasonId == "attended-session" || score.ReasonId == "did-not-attend"))
            .Select(score => score.MemberId).Distinct().ToListAsync(cancellationToken)).ToHashSet(StringComparer.Ordinal);

    public async Task<int> AddMissingAttendanceAsync(IReadOnlyCollection<ScoutScore> scores, CancellationToken cancellationToken)
    {
        if (scores.Count == 0) return 0;
        var date = scores.First().ScoreDate;
        if (scores.Any(score => score.ScoreDate != date))
            throw new ArgumentException("Attendance scores must have the same date.", nameof(scores));
        if (!db.Database.IsRelational())
        {
            var existing = await GetAttendanceMemberIdsAsync(date, cancellationToken);
            var additions = scores.Where(score => !existing.Contains(score.MemberId)).ToArray();
            await AddRangeAsync(additions, cancellationToken);
            return additions.Length;
        }
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var existing = await GetAttendanceMemberIdsAsync(date, cancellationToken);
            var additions = scores.Where(score => !existing.Contains(score.MemberId)).ToArray();
            await AddRangeAsync(additions, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return additions.Length;
        });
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

    public async Task<int> ToggleDisplayedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var query = db.ScoutScores.Where(score => ids.Contains(score.Id) && !score.IsDeleted);
        if (!db.Database.IsRelational())
        {
            var scores = await query.ToListAsync(cancellationToken);
            if (scores.Count != ids.Count) return 0;
            foreach (var score in scores)
                score.Displayed = !score.Displayed;
            await db.SaveChangesAsync(cancellationToken);
            return scores.Count;
        }

        // Retrying an uncertain commit could invert the same scores twice.
        var strategy = new ToggleExecutionStrategy(db);
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var updated = await query.ExecuteUpdateAsync(
                setters => setters.SetProperty(score => score.Displayed, score => !score.Displayed), cancellationToken);
            if (updated != ids.Count) return 0;
            await transaction.CommitAsync(cancellationToken);
            return updated;
        });
    }

    private sealed class ToggleExecutionStrategy(DbContext context) : ExecutionStrategy(context, 0, TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception) => false;
    }
}
