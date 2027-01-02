using ProgramX.Model;

namespace ProgramX.Domain;

public sealed record ScoutScoreManagementRecord(ScoutScore Score, string EnteredBy);

public sealed record ScoutScoreManagementPage(
    IReadOnlyList<ScoutScoreManagementRecord> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record ScoutScoreManagementQuery(
    string? TermId,
    int? ScoreValue,
    string? ReasonId,
    string? EnteredBy,
    string SortBy,
    bool Descending,
    int Page,
    int PageSize);

public interface IScoutScoreRepository
{
    Task<IReadOnlyList<ScoutScore>> GetPublicByTermAsync(string termId, CancellationToken cancellationToken);
    /// <summary>Includes undisplayed scores, so callers must first verify the scouting role.</summary>
    Task<IReadOnlyList<ScoutScore>> GetActiveByTermAsync(string termId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DateOnly>> GetNonDisplayedDatesByTermAsync(string termId, CancellationToken cancellationToken);
    Task<ScoutScoreManagementPage> GetManagementPageAsync(ScoutScoreManagementQuery query, CancellationToken cancellationToken);
    Task<ScoutScoreManagementRecord?> GetManagementByIdAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(ScoutScore score, CancellationToken cancellationToken);
    Task AddRangeAsync(IReadOnlyCollection<ScoutScore> scores, CancellationToken cancellationToken);
    Task<IReadOnlySet<string>> GetAttendanceMemberIdsAsync(DateOnly date, CancellationToken cancellationToken);
    Task<int> AddMissingAttendanceAsync(IReadOnlyCollection<ScoutScore> scores, CancellationToken cancellationToken);
    Task<int> SoftDeleteAsync(IReadOnlyCollection<Guid> ids, Guid deletedByUserId, DateTimeOffset deletedAt, CancellationToken cancellationToken);
    Task<int> ToggleDisplayedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
