namespace ProgramX.Contract;

/// <summary>An OSM term available for Scout score selection.</summary>
public sealed record ScoutScoreTermDto(string Id, string Name, DateTimeOffset StartDate, DateTimeOffset EndDate, bool IsCurrent);

/// <summary>A fixed Scout score reason and its signed value.</summary>
public sealed record ScoutScoreReasonDto(string Id, string Name, int Score);

/// <summary>A date and cumulative Patrol score in the public chart.</summary>
public sealed record ScoutScoreChartPointDto(DateTimeOffset Date, int Total);

/// <summary>A Patrol's cumulative score series for a term.</summary>
public sealed record ScoutScoreChartSeriesDto(
    string PatrolId,
    string PatrolName,
    IReadOnlyList<ScoutScoreChartPointDto> Points,
    IReadOnlyList<ScoutScoreChartPointDto> ObservedPoints);

/// <summary>A public score item for the current week.</summary>
public sealed record ScoutScoreWeekItemDto(DateTimeOffset Date, int Score, string Reason);

/// <summary>A Patrol's latest scoring week and comparison with the preceding week.</summary>
public sealed record ScoutScoreScoringWeekDto(
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset PreviousStartDate,
    DateTimeOffset PreviousEndDate,
    int Difference,
    IReadOnlyList<ScoutScoreWeekItemDto> Scores);

/// <summary>Public score totals and weekly details for one Patrol.</summary>
public sealed record ScoutScorePatrolSummaryDto(
    string PatrolId,
    string PatrolName,
    int CurrentTotal,
    int? WeeklyDifference,
    IReadOnlyList<ScoutScoreWeekItemDto> CurrentWeekScores,
    ScoutScoreScoringWeekDto LatestScoringWeek);

/// <summary>A public score entry in weekly Patrol activity.</summary>
public sealed record ScoutScoreActivityDto(DateTimeOffset Date, string PatrolName, string Reason, int Score);

/// <summary>Public activity in the current or latest scoring week of the selected term.</summary>
public sealed record ScoutScoreActivityWeekDto(
    bool IsCurrentWeek,
    DateTimeOffset? StartDate,
    DateTimeOffset? EndDate,
    IReadOnlyList<ScoutScoreActivityDto> Scores);

/// <summary>Count of weeks containing undisplayed scores and the latest displayed scoring week.</summary>
public sealed record ScoutScoreUndisplayedWeeksDto(
    int Count,
    DateTimeOffset? MostRecentDisplayedWeekStart,
    DateTimeOffset? MostRecentDisplayedWeekEnd);

/// <summary>Chart and Patrol summaries for one selected OSM term. Undisplayed scores are included only for the scouting role.</summary>
public sealed record ScoutScoreDashboardDto(
    string TermId,
    string TermName,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    IReadOnlyList<ScoutScoreChartSeriesDto> Series,
    IReadOnlyList<ScoutScorePatrolSummaryDto> Patrols,
    IReadOnlyList<ScoutScoreActivityDto> PreviousWeekActivity,
    ScoutScoreActivityWeekDto ActivityWeek,
    ScoutScoreUndisplayedWeeksDto UndisplayedWeeks,
    bool IncludesUndisplayed);

/// <summary>A score row shown to an authorized score manager.</summary>
public sealed record ScoutScoreManagementItemDto(
    Guid Id,
    DateTimeOffset EnteredAt,
    DateTimeOffset ScoreDate,
    int Score,
    string ReasonId,
    string Reason,
    bool Displayed,
    string EnteredBy,
    string? TermId,
    string? TermName);

/// <summary>A page of active scores shown to an authorized score manager.</summary>
public sealed record ScoutScoreManagementPageDto(
    IReadOnlyList<ScoutScoreManagementItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>An OSM Member choice for an authorized score manager.</summary>
public sealed record ScoutScoreMemberDto(string MemberId, string Name, string PatrolId, string PatrolName);

/// <summary>Request to add one score for an OSM Member.</summary>
public sealed record CreateScoutScoreRequest(
    string? MemberId,
    DateTimeOffset? ScoreDate,
    string? ReasonId,
    string? Details,
    bool? Displayed);

/// <summary>A resolved score row submitted for an atomic CSV import.</summary>
public sealed record ScoutScoreImportItemRequest(
    string? MemberId,
    DateTimeOffset? ScoreDate,
    string? ReasonId,
    string? Details);

/// <summary>Resolved rows to persist as one all-or-nothing CSV import.</summary>
public sealed record CommitScoutScoreImportRequest(IReadOnlyList<ScoutScoreImportItemRequest>? Items);

/// <summary>One parsed CSV row, its validation errors, and whether its Member was not found.</summary>
public sealed record ScoutScoreImportPreviewRowDto(
    int RowNumber,
    string Member,
    DateTimeOffset? ScoreDate,
    string Reason,
    string? Details,
    string? MemberId,
    string? PatrolId,
    string? PatrolName,
    string? ReasonId,
    int? Score,
    IReadOnlyList<ScoutScoreReasonDto> CandidateReasons,
    IReadOnlyList<string> Errors,
    bool MemberNotFound);

/// <summary>A non-persistent preview of a CSV score import.</summary>
public sealed record ScoutScoreImportPreviewDto(IReadOnlyList<ScoutScoreImportPreviewRowDto> Rows);

/// <summary>Numbers of score entries created and rows skipped because their Members were not found.</summary>
public sealed record ScoutScoreImportResultDto(int CreatedCount, int SkippedCount);

/// <summary>One proposed attendance score for a Member.</summary>
public sealed record ScoutAttendanceRowDto(string MemberId, string Name, string PatrolName, bool? Present, string? Mark, bool AlreadyScored);

/// <summary>A proposed attendance update that must be confirmed before saving.</summary>
public sealed record ScoutAttendancePreviewDto(DateOnly Date, string Revision, IReadOnlyList<ScoutAttendanceRowDto> Rows);

/// <summary>Confirmation of a previously previewed attendance update.</summary>
public sealed record CommitScoutAttendanceRequest(DateOnly Date, string Revision);

/// <summary>Score IDs to soft-delete in one management operation.</summary>
public sealed record DeleteScoutScoresRequest(IReadOnlyList<Guid>? Ids);

/// <summary>Score IDs whose displayed values should be inverted.</summary>
public sealed record ToggleScoutScoresDisplayedRequest(IReadOnlyList<Guid>? Ids);
