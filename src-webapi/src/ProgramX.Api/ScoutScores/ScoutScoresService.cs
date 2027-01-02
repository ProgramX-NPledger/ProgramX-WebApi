using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using ProgramX.Contract;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Api.ScoutScores;

public sealed class ScoutScoresService(
    IScoutScoreRepository scores,
    IOsmScoreDirectoryClient osm,
    TimeProvider clock) : IScoutScoresService
{
    private static readonly string[] SortColumns =
        ["enteredAt", "scoreDate", "score", "reason", "displayed", "enteredBy", "term"];

    public async Task<IReadOnlyList<ScoutScoreTermDto>> GetTermsAsync(CancellationToken cancellationToken)
    {
        var today = Today();
        var terms = await osm.GetTermsAsync(cancellationToken);
        return terms.Select(term => ToTermDto(term, today)).ToArray();
    }

    public Task<IReadOnlyList<ScoutScoreReasonDto>> GetReasonsAsync() =>
        Task.FromResult<IReadOnlyList<ScoutScoreReasonDto>>(ScoutScoreRules.Reasons.Select(ToReasonDto).ToArray());

    public async Task<ScoutScoreDashboardDto?> GetDashboardAsync(string? termId, CancellationToken cancellationToken, bool includeUndisplayed = false)
    {
        var terms = await osm.GetTermsAsync(cancellationToken);
        if (terms.Count == 0)
            return null;

        var today = Today();
        var selected = string.IsNullOrWhiteSpace(termId)
            ? terms.FirstOrDefault(term => term.StartDate <= today && today <= term.EndDate)
                ?? terms.OrderByDescending(term => term.StartDate).First()
            : terms.SingleOrDefault(term => string.Equals(term.Id, termId, StringComparison.Ordinal));
        if (selected is null)
            return null;

        var ledger = includeUndisplayed
            ? await scores.GetActiveByTermAsync(selected.Id, cancellationToken)
            : await scores.GetPublicByTermAsync(selected.Id, cancellationToken);
        var undisplayedDates = await scores.GetNonDisplayedDatesByTermAsync(selected.Id, cancellationToken);
        var weekStart = StartOfWeek(today);
        var previousWeekStart = weekStart.AddDays(-7);
        var grouped = ledger.GroupBy(score => score.PatrolId, StringComparer.Ordinal)
            .Select(group =>
            {
                var ordered = group.OrderBy(score => score.ScoreDate).ThenBy(score => score.EnteredAt).ToArray();
                var latest = ordered[^1];
                return new
                {
                    PatrolId = group.Key,
                    PatrolName = ScoutScorePatrolName.Normalize(latest.PatrolName),
                    Scores = ordered,
                    LatestWeekStart = StartOfWeek(latest.ScoreDate)
                };
            })
            .OrderBy(group => group.PatrolName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(group => group.PatrolId, StringComparer.Ordinal)
            .ToArray();

        var series = grouped.Select(group =>
        {
            var byDate = group.Scores.GroupBy(score => score.ScoreDate)
                .ToDictionary(date => date.Key, date => date.Sum(score => score.ScoreValue));
            var points = new List<ScoutScoreChartPointDto>();
            var observedPoints = new List<ScoutScoreChartPointDto>();
            var cumulative = 0;
            for (var date = selected.StartDate; ; date = date.AddDays(1))
            {
                var hasScore = byDate.TryGetValue(date, out var daily);
                if (hasScore)
                    cumulative += daily;
                var point = new ScoutScoreChartPointDto(ToDateTimeOffset(date), cumulative);
                points.Add(point);
                if (hasScore)
                    observedPoints.Add(point);
                if (date == selected.EndDate)
                    break;
            }
            return new ScoutScoreChartSeriesDto(group.PatrolId, group.PatrolName, points, observedPoints);
        }).ToArray();

        var patrols = grouped.Select(group =>
        {
            var currentWeek = group.Scores
                .Where(score => score.ScoreDate >= weekStart && score.ScoreDate <= weekStart.AddDays(6))
                .OrderBy(score => score.ScoreDate)
                .ThenBy(score => score.EnteredAt)
                .ToArray();
            var currentWeekTotal = currentWeek.Sum(score => score.ScoreValue);
            var previousWeek = group.Scores.Where(score =>
                score.ScoreDate >= previousWeekStart && score.ScoreDate < weekStart).ToArray();
            var hasWeekData = currentWeek.Length > 0 || previousWeek.Length > 0;
            var latestWeek = group.Scores.Where(score =>
                score.ScoreDate >= group.LatestWeekStart && score.ScoreDate <= ShiftDate(group.LatestWeekStart, 6)).ToArray();
            var priorWeek = group.Scores.Where(score =>
                score.ScoreDate >= ShiftDate(group.LatestWeekStart, -7) && score.ScoreDate < group.LatestWeekStart).ToArray();
            return new ScoutScorePatrolSummaryDto(
                group.PatrolId,
                group.PatrolName,
                group.Scores.Where(score => score.ScoreDate <= today).Sum(score => score.ScoreValue),
                hasWeekData ? currentWeekTotal - previousWeek.Sum(score => score.ScoreValue) : null,
                currentWeek.Select(score => new ScoutScoreWeekItemDto(
                    ToDateTimeOffset(score.ScoreDate), score.ScoreValue, score.ReasonName)).ToArray(),
                new ScoutScoreScoringWeekDto(
                    ToDateTimeOffset(group.LatestWeekStart),
                    ToDateTimeOffset(ShiftDate(group.LatestWeekStart, 6)),
                    ToDateTimeOffset(ShiftDate(group.LatestWeekStart, -7)),
                    ToDateTimeOffset(ShiftDate(group.LatestWeekStart, -1)),
                    latestWeek.Sum(score => score.ScoreValue) - priorWeek.Sum(score => score.ScoreValue),
                    latestWeek.Select(score => new ScoutScoreWeekItemDto(
                        ToDateTimeOffset(score.ScoreDate), score.ScoreValue, score.ReasonName)).ToArray()));
        }).ToArray();

        var previousWeekActivity = grouped
            .SelectMany(group => group.Scores
                .Where(score => score.ScoreDate >= ShiftDate(group.LatestWeekStart, -7) &&
                    score.ScoreDate < group.LatestWeekStart)
                .Select(score => new { group.PatrolName, Score = score }))
            .OrderByDescending(item => item.Score.ScoreDate)
            .ThenByDescending(item => item.Score.EnteredAt)
            .ThenBy(item => item.Score.Id)
            .Select(item => new ScoutScoreActivityDto(
                ToDateTimeOffset(item.Score.ScoreDate), item.PatrolName, item.Score.ReasonName, item.Score.ScoreValue))
            .ToArray();

        var isCurrentTerm = selected.StartDate <= today && today <= selected.EndDate;
        DateOnly? latestScoringWeek = grouped.Length > 0 ? grouped.Max(group => group.LatestWeekStart) : null;
        // What the public sees, even when this response also contains undisplayed scores.
        DateOnly? latestDisplayedWeek = ledger.Where(score => score.Displayed)
            .Select(score => (DateOnly?)StartOfWeek(score.ScoreDate))
            .Max();
        DateOnly? activityStart = isCurrentTerm
            ? weekStart
            : latestScoringWeek;
        var activityEnd = activityStart is { } start ? ShiftDate(start, 6) : (DateOnly?)null;
        var activityScores = grouped
            .SelectMany(group => group.Scores
                .Where(score => activityStart is { } from && activityEnd is { } to &&
                    score.ScoreDate >= from && score.ScoreDate <= to)
                .Select(score => new { group.PatrolName, Score = score }))
            .OrderByDescending(item => item.Score.ScoreDate)
            .ThenByDescending(item => item.Score.EnteredAt)
            .ThenBy(item => item.Score.Id)
            .Select(item => new ScoutScoreActivityDto(
                ToDateTimeOffset(item.Score.ScoreDate), item.PatrolName, item.Score.ReasonName, item.Score.ScoreValue))
            .ToArray();

        return new ScoutScoreDashboardDto(
            selected.Id,
            selected.Name,
            ToDateTimeOffset(selected.StartDate),
            ToDateTimeOffset(selected.EndDate),
            series,
            patrols,
            previousWeekActivity,
            new ScoutScoreActivityWeekDto(
                isCurrentTerm,
                activityStart is { } activityFrom ? ToDateTimeOffset(activityFrom) : null,
                activityEnd is { } activityTo ? ToDateTimeOffset(activityTo) : null,
                activityScores),
            new ScoutScoreUndisplayedWeeksDto(
                undisplayedDates.Select(StartOfWeek).Distinct().Count(),
                latestDisplayedWeek is { } latestStart ? ToDateTimeOffset(latestStart) : null,
                latestDisplayedWeek is { } latestEnd ? ToDateTimeOffset(ShiftDate(latestEnd, 6)) : null),
            includeUndisplayed);
    }

    public async Task<IReadOnlyList<ScoutScoreMemberDto>> GetMembersAsync(CancellationToken cancellationToken)
    {
        var members = await osm.GetMembersAsync(cancellationToken);
        return members.Select(member => new ScoutScoreMemberDto(member.Id, member.Name, member.PatrolId, member.PatrolName)).ToArray();
    }

    public async Task<ScoutScoreManagementPageDto> GetManagementPageAsync(
        ScoutScoreManagementQuery query, CancellationToken cancellationToken)
    {
        if (query.Page < 1 || query.PageSize is < 1 or > 15 ||
            !SortColumns.Contains(query.SortBy, StringComparer.Ordinal) ||
            query.ScoreValue is not null and not (-1 or 1) ||
            !string.IsNullOrWhiteSpace(query.ReasonId) && ScoutScoreRules.FindReason(query.ReasonId) is null ||
            query.EnteredBy?.Length > 100)
            throw new ScoutScoreValidationException("The management query is invalid.");

        var result = await scores.GetManagementPageAsync(query, cancellationToken);
        return new ScoutScoreManagementPageDto(
            result.Items.Select(item => ToManagementDto(item.Score, item.EnteredBy)).ToArray(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }

    public async Task<ScoutScoreManagementItemDto?> GetManagementByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await scores.GetManagementByIdAsync(id, cancellationToken);
        return item is null ? null : ToManagementDto(item.Score, item.EnteredBy);
    }

    public async Task<ScoutScoreManagementItemDto> AddAsync(
        CreateScoutScoreRequest request, Guid enteredByUserId, CancellationToken cancellationToken)
    {
        var requestedDate = request.ScoreDate
            ?? throw new ScoutScoreValidationException("A score date is required.");
        ValidateDate(requestedDate);
        ValidateDetails(request.Details);
        var memberId = RequiredText(request.MemberId, "A Member is required.");
        var reason = ScoutScoreRules.FindReason(request.ReasonId)
            ?? throw new ScoutScoreValidationException("Select a valid score reason.");
        var member = await FindMemberAsync(memberId, cancellationToken);
        var scoreDate = DateOnly.FromDateTime(requestedDate.UtcDateTime);
        var term = await FindTermAsync(scoreDate, cancellationToken);
        var score = CreateEntry(member, scoreDate, reason, request.Details, request.Displayed ?? true, term, enteredByUserId);

        await scores.AddAsync(score, cancellationToken);
        var created = await scores.GetManagementByIdAsync(score.Id, cancellationToken)
            ?? throw new InvalidOperationException("The saved score could not be retrieved.");
        return ToManagementDto(created.Score, created.EnteredBy);
    }

    public async Task<ScoutScoreImportPreviewDto> PreviewImportAsync(string csv, CancellationToken cancellationToken)
    {
        var rows = ScoutScoreCsvParser.Parse(csv);
        var members = await osm.GetMembersAsync(cancellationToken);
        var reasons = ScoutScoreRules.Reasons;
        var preview = new List<ScoutScoreImportPreviewRowDto>(rows.Count);
        foreach (var row in rows)
        {
            var errors = row.Errors.ToList();
            var scoreDate = DateOnly.TryParseExact(
                row.Date, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate)
                ? parsedDate
                : (DateOnly?)null;
            if (scoreDate is null)
                errors.Add("Date must use dd/MM/yyyy.");
            if (string.IsNullOrWhiteSpace(row.Member))
                errors.Add("Member is required.");

            var memberMatches = string.IsNullOrWhiteSpace(row.Member)
                ? []
                : members.Where(member => string.Equals(member.Name, row.Member, StringComparison.OrdinalIgnoreCase)).ToArray();
            OsmScoreMember? member = memberMatches.Length == 1 ? memberMatches[0] : null;
            var memberNotFound = !string.IsNullOrWhiteSpace(row.Member) && memberMatches.Length == 0;
            if (memberNotFound)
                errors.Add("Member did not match an active OSM Member.");
            else if (memberMatches.Length > 1)
                errors.Add("Member matched more than one OSM Member.");

            var matchingReasons = string.IsNullOrWhiteSpace(row.Reason)
                ? []
                : reasons.Where(reason => string.Equals(reason.Name, row.Reason, StringComparison.Ordinal)).ToArray();
            ScoutScoreReason? reason = matchingReasons.Length == 1 ? matchingReasons[0] : null;
            if (string.IsNullOrWhiteSpace(row.Reason))
                errors.Add("Reason is required.");
            else if (matchingReasons.Length != 1)
                errors.Add(matchingReasons.Length == 0
                    ? "Map this row to a reason from the fixed catalogue."
                    : "Select which signed score this reason represents.");

            preview.Add(new ScoutScoreImportPreviewRowDto(
                row.RowNumber,
                row.Member,
                scoreDate.HasValue ? ToDateTimeOffset(scoreDate.Value) : null,
                row.Reason,
                row.Details,
                member?.Id,
                member?.PatrolId,
                member?.PatrolName,
                reason?.Id,
                reason?.Score,
                (matchingReasons.Length == 0 ? reasons : matchingReasons).Select(ToReasonDto).ToArray(),
                errors,
                memberNotFound));
        }

        return new ScoutScoreImportPreviewDto(preview);
    }

    public async Task<ScoutScoreImportResultDto> CommitImportAsync(
        CommitScoutScoreImportRequest request, Guid enteredByUserId, CancellationToken cancellationToken)
    {
        if (request.Items is null or { Count: 0 } || request.Items.Count > 1000)
            throw new ScoutScoreValidationException("The import must contain between 1 and 1,000 rows.");

        var members = await osm.GetMembersAsync(cancellationToken);
        var terms = await osm.GetTermsAsync(cancellationToken);
        var resolved = new List<(OsmScoreMember Member, DateOnly Date, ScoutScoreReason Reason, string? Details, OsmScoreTerm? Term)>();
        var errors = new List<string>();
        var skippedCount = 0;
        for (var index = 0; index < request.Items.Count; index++)
        {
            var item = request.Items[index];
            if (item is null)
            {
                errors.Add($"Row {index + 1}: A score row is required.");
                continue;
            }
            try
            {
                var memberId = RequiredText(item.MemberId, "Member is required.");
                var memberMatches = members.Where(member => member.Id == memberId).ToArray();
                if (memberMatches.Length == 0)
                {
                    skippedCount++;
                    continue;
                }
                if (memberMatches.Length != 1)
                    throw new ScoutScoreValidationException("Member did not match a unique active OSM Member.");
                var requestedDate = item.ScoreDate
                    ?? throw new ScoutScoreValidationException("A score date is required.");
                ValidateDate(requestedDate);
                ValidateDetails(item.Details);
                var reason = ScoutScoreRules.FindReason(item.ReasonId)
                    ?? throw new ScoutScoreValidationException("Select a valid score reason.");
                var date = DateOnly.FromDateTime(requestedDate.UtcDateTime);
                resolved.Add((memberMatches[0], date, reason, item.Details, ResolveTerm(terms, date)));
            }
            catch (ScoutScoreValidationException exception)
            {
                errors.Add($"Row {index + 1}: {exception.Message}");
            }
        }
        if (errors.Count > 0)
            throw new ScoutScoreValidationException(string.Join(" ", errors));
        if (resolved.Count == 0)
            throw new ScoutScoreValidationException("No scores can be imported because no submitted Members were found in OSM.");

        var createdAt = clock.GetUtcNow();
        var entities = resolved.Select(row => CreateEntry(
            row.Member, row.Date, row.Reason, row.Details, true, row.Term, enteredByUserId, createdAt)).ToArray();
        await scores.AddRangeAsync(entities, cancellationToken);
        return new ScoutScoreImportResultDto(entities.Length, skippedCount);
    }

    public async Task<ScoutAttendancePreviewDto> PreviewAttendanceAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var (term, attendance) = await LoadAttendanceAsync(date, cancellationToken);
        var existing = await scores.GetAttendanceMemberIdsAsync(date, cancellationToken);
        var rows = attendance.Select(item => new ScoutAttendanceRowDto(item.Member.Id, item.Member.Name,
            item.Member.PatrolName, item.Present, item.Mark, existing.Contains(item.Member.Id))).ToArray();
        return new ScoutAttendancePreviewDto(date, AttendanceRevision(date, term, attendance, rows), rows);
    }

    public async Task<ScoutScoreImportResultDto> CommitAttendanceAsync(
        CommitScoutAttendanceRequest request, Guid enteredByUserId, CancellationToken cancellationToken)
    {
        var (term, attendance) = await LoadAttendanceAsync(request.Date, cancellationToken);
        var existing = await scores.GetAttendanceMemberIdsAsync(request.Date, cancellationToken);
        var rows = attendance.Select(item => new ScoutAttendanceRowDto(item.Member.Id, item.Member.Name,
            item.Member.PatrolName, item.Present, item.Mark, existing.Contains(item.Member.Id))).ToArray();
        if (request.Revision != AttendanceRevision(request.Date, term, attendance, rows))
            throw new ScoutScoreValidationException("Attendance or existing scores changed. Preview the update again.");
        var entries = attendance.Where(item => item.Present.HasValue && !existing.Contains(item.Member.Id))
            .Select(item => CreateEntry(item.Member, request.Date,
                ScoutScoreRules.FindReason(item.Present == true ? "attended-session" : "did-not-attend")!,
                null, true, term, enteredByUserId)).ToArray();
        var created = await scores.AddMissingAttendanceAsync(entries, cancellationToken);
        return new ScoutScoreImportResultDto(created, attendance.Count - created);
    }

    private async Task<(OsmScoreTerm Term, IReadOnlyList<OsmScoreAttendance> Attendance)> LoadAttendanceAsync(
        DateOnly date, CancellationToken cancellationToken)
    {
        if (date == default)
            throw new ScoutScoreValidationException("Choose a valid attendance date.");
        var term = ResolveTerm(await osm.GetTermsAsync(cancellationToken), date)
            ?? throw new ScoutScoreValidationException("The selected date must belong to exactly one OSM term.");
        return (term, await osm.GetAttendanceAsync(term, date, cancellationToken));
    }

    private static string AttendanceRevision(DateOnly date, OsmScoreTerm term, IReadOnlyList<OsmScoreAttendance> attendance,
        IReadOnlyList<ScoutAttendanceRowDto> rows) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { date, term, attendance, rows })));

    public async Task<bool> SoftDeleteAsync(
        IReadOnlyCollection<Guid> ids, Guid deletedByUserId, CancellationToken cancellationToken)
    {
        var uniqueIds = ids.Distinct().ToArray();
        if (uniqueIds.Length == 0 || uniqueIds.Length > 100)
            throw new ScoutScoreValidationException("Select between 1 and 100 scores to delete.");
        var deleted = await scores.SoftDeleteAsync(uniqueIds, deletedByUserId, clock.GetUtcNow(), cancellationToken);
        return deleted == uniqueIds.Length;
    }

    public async Task<bool> ToggleDisplayedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var uniqueIds = ids.Distinct().ToArray();
        if (uniqueIds.Length == 0 || uniqueIds.Length > 100)
            throw new ScoutScoreValidationException("Select between 1 and 100 scores to toggle.");
        return await scores.ToggleDisplayedAsync(uniqueIds, cancellationToken) == uniqueIds.Length;
    }

    private async Task<OsmScoreMember> FindMemberAsync(string id, CancellationToken cancellationToken)
    {
        var matches = (await osm.GetMembersAsync(cancellationToken)).Where(member => member.Id == id).ToArray();
        return matches.Length == 1
            ? matches[0]
            : throw new ScoutScoreValidationException("The Member was not found in OSM.");
    }

    private async Task<OsmScoreTerm?> FindTermAsync(DateOnly scoreDate, CancellationToken cancellationToken) =>
        ResolveTerm(await osm.GetTermsAsync(cancellationToken), scoreDate);

    private static OsmScoreTerm? ResolveTerm(IReadOnlyList<OsmScoreTerm> terms, DateOnly scoreDate)
    {
        var matches = terms.Where(term => scoreDate >= term.StartDate && scoreDate <= term.EndDate).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private ScoutScore CreateEntry(
        OsmScoreMember member, DateOnly date, ScoutScoreReason reason, string? details,
        bool displayed, OsmScoreTerm? term, Guid enteredByUserId, DateTimeOffset? enteredAt = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            MemberId = member.Id,
            PatrolId = member.PatrolId,
            PatrolName = member.PatrolName,
            ScoreDate = date,
            EnteredAt = enteredAt ?? clock.GetUtcNow(),
            EnteredByUserId = enteredByUserId,
            ReasonId = reason.Id,
            ReasonName = reason.Name,
            ScoreValue = reason.Score,
            Details = details,
            Displayed = displayed,
            TermId = term?.Id,
            TermName = term?.Name
        };

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private static DateOnly StartOfWeek(DateOnly date)
    {
        var daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-daysSinceMonday);
    }

    private static DateOnly ShiftDate(DateOnly date, int days) =>
        DateOnly.FromDayNumber(Math.Clamp(date.DayNumber + days, DateOnly.MinValue.DayNumber, DateOnly.MaxValue.DayNumber));

    private static void ValidateDate(DateTimeOffset date)
    {
        if (date.Offset != TimeSpan.Zero || date.TimeOfDay != TimeSpan.Zero)
            throw new ScoutScoreValidationException("Score dates must be date-only GMT values.");
    }

    private static void ValidateDetails(string? details)
    {
        if (details?.Length > 2000)
            throw new ScoutScoreValidationException("Score details cannot exceed 2,000 characters.");
    }

    private static string RequiredText(string? value, string message)
    {
        var result = value?.Trim();
        return !string.IsNullOrEmpty(result) && result.Length <= 128 && !result.Any(char.IsControl)
            ? result
            : throw new ScoutScoreValidationException(message);
    }

    private static ScoutScoreTermDto ToTermDto(OsmScoreTerm term, DateOnly today) =>
        new(term.Id, term.Name, ToDateTimeOffset(term.StartDate), ToDateTimeOffset(term.EndDate),
            today >= term.StartDate && today <= term.EndDate);

    private static ScoutScoreReasonDto ToReasonDto(ScoutScoreReason reason) =>
        new(reason.Id, reason.Name, reason.Score);

    private static ScoutScoreManagementItemDto ToManagementDto(ScoutScore score, string enteredBy) =>
        new(score.Id, score.EnteredAt, ToDateTimeOffset(score.ScoreDate), score.ScoreValue,
            score.ReasonId, score.ReasonName, score.Displayed, enteredBy, score.TermId, score.TermName);

    private static DateTimeOffset ToDateTimeOffset(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
}
