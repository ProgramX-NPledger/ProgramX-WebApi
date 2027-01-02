using ProgramX.Contract;
using ProgramX.Domain;

namespace ProgramX.Api.ScoutScores;

public sealed class ScoutScoreValidationException(string message) : Exception(message);

public interface IScoutScoresService
{
    Task<IReadOnlyList<ScoutScoreTermDto>> GetTermsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ScoutScoreReasonDto>> GetReasonsAsync();
    Task<ScoutScoreDashboardDto?> GetDashboardAsync(string? termId, CancellationToken cancellationToken, bool includeUndisplayed = false);
    Task<IReadOnlyList<ScoutScoreMemberDto>> GetMembersAsync(CancellationToken cancellationToken);
    Task<ScoutScoreManagementPageDto> GetManagementPageAsync(ScoutScoreManagementQuery query, CancellationToken cancellationToken);
    Task<ScoutScoreManagementItemDto?> GetManagementByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ScoutScoreManagementItemDto> AddAsync(CreateScoutScoreRequest request, Guid enteredByUserId, CancellationToken cancellationToken);
    Task<ScoutScoreImportPreviewDto> PreviewImportAsync(string csv, CancellationToken cancellationToken);
    Task<ScoutScoreImportResultDto> CommitImportAsync(CommitScoutScoreImportRequest request, Guid enteredByUserId, CancellationToken cancellationToken);
    Task<ScoutAttendancePreviewDto> PreviewAttendanceAsync(DateOnly date, CancellationToken cancellationToken);
    Task<ScoutScoreImportResultDto> CommitAttendanceAsync(CommitScoutAttendanceRequest request, Guid enteredByUserId, CancellationToken cancellationToken);
    Task<bool> SoftDeleteAsync(IReadOnlyCollection<Guid> ids, Guid deletedByUserId, CancellationToken cancellationToken);
    Task<bool> ToggleDisplayedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
