namespace ProgramX.Contract;

/// <summary>Visits and Parent Portal navigations recorded on one day.</summary>
public sealed record ScoutRequestDayDto(DateOnly Date, int Visits, int ParentPortalVisits);

/// <summary>Visit count for one combination of the src and typ query parameters.</summary>
public sealed record ScoutRequestSourceDto(string? Source, string? Type, int Count);

/// <summary>Chart data for Scout page requests in a term.</summary>
public sealed record ScoutRequestSummaryDto(
    DateOnly StartDate,
    DateOnly EndDate,
    IReadOnlyList<ScoutRequestDayDto> Days,
    IReadOnlyList<ScoutRequestSourceDto> Sources);

/// <summary>One recorded Scout page request.</summary>
public sealed record ScoutRequestItemDto(
    long Id,
    DateTimeOffset RecordedAt,
    string Page,
    string? Username,
    string? Source,
    string? Type,
    bool ParentPortal,
    string? Referrer,
    int? StatusCode,
    double? DurationMs,
    string Browser);

public sealed record ScoutRequestPageDto(IReadOnlyList<ScoutRequestItemDto> Items, int Page, int PageSize, int TotalCount);

/// <summary>Filtering, sorting and paging for Scout page requests.</summary>
public sealed record ScoutRequestQuery
{
    public string? TermId { get; init; }
    public int Page { get; init; } = 1;
    public string SortBy { get; init; } = "recordedAt";
    public string SortDirection { get; init; } = "desc";
    public DateOnly? Date { get; init; }
    public string? PagePath { get; init; }
    public string? Username { get; init; }
    /// <summary>Exact src value, or "(none)" for requests without one.</summary>
    public string? Source { get; init; }
    /// <summary>Exact typ value, or "(none)" for requests without one.</summary>
    public string? Type { get; init; }
    public bool? ParentPortal { get; init; }
    public string? Referrer { get; init; }
    public int? StatusCode { get; init; }
    public double? MinimumDurationMs { get; init; }
    public string? Browser { get; init; }
}
