using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using ProgramX.Api.Osm;

namespace ProgramX.Api.Scouts;

/// <summary>A badge linked to an upcoming meeting or event.</summary>
public sealed record UpcomingScoutsBadge(string Name, string ImageUrl);

/// <summary>One upcoming event or meeting with local date, time, duration, helper status and requested count, linked badges and public description.</summary>
public sealed record UpcomingScoutsActivity(
    string Id, string Type, string Title, DateOnly Date, string? StartTime, string? EndTime, bool? NeedsHelpers,
    IReadOnlyList<UpcomingScoutsBadge>? Badges, int? DurationDays, bool? AtHomeEnabled = null, string? Description = null,
    bool DescriptionUnavailable = false, int? HelpersRequired = null);

public sealed record UpcomingSummaryItem(UpcomingScoutsActivity Activity, string Term);

/// <summary>One progressively loaded piece of an activity.</summary>
public sealed record UpcomingActivityExtra(string? Description = null, bool? Enabled = null,
    IReadOnlyList<UpcomingScoutsBadge>? Badges = null, bool? HasFiles = null,
    string? StartTime = null, string? EndTime = null);

/// <summary>An item in the kit list for an upcoming event.</summary>
public sealed record UpcomingScoutsKitItem(string Heading, string Name, string? Description, int Quantity);

/// <summary>The kit list assigned to an upcoming event.</summary>
public sealed record UpcomingScoutsKitList(string Name, string? Instructions, IReadOnlyList<UpcomingScoutsKitItem> Items);

/// <summary>Parent-facing confirmation deadline and change settings for an event.</summary>
public sealed record UpcomingScoutsBookingSettings(DateOnly? ConfirmationDeadline, bool ConfirmationDeadlineAvailable, bool? AllowChanges);

/// <summary>Selected content for a programme activity.</summary>
public sealed record UpcomingScoutsAtHomeActivity(string Id, string Title, string? Description, string? Resources, string? Instructions);

/// <summary>At-home introduction and selected activities.</summary>
public sealed record UpcomingScoutsAtHome(string? Introduction, IReadOnlyList<UpcomingScoutsAtHomeActivity> Activities);

/// <summary>An upcoming activity and its parent-facing event details.</summary>
public sealed record UpcomingScoutsActivityDetail(
    UpcomingScoutsActivity Activity, string? Description, UpcomingScoutsKitList? KitList,
    int? MaximumAttendees, bool AttendanceLimitUnavailable, UpcomingScoutsBookingSettings? BookingSettings,
    UpcomingScoutsAtHome? AtHome = null, bool AtHomeUnavailable = false);

/// <summary>Leader-only staffing details for a meeting.</summary>
public sealed record UpcomingMeetingStaffing(
    string? LeaderName, bool LeaderNameAvailable, string? LeaderNotes, int? AdultsRequired, string? AdultNotes);

/// <summary>Leader-only notes, activities and staffing for an upcoming meeting.</summary>
public sealed record UpcomingMeetingSchedule(
    string? Preparation, string? StartOfMeeting, string? Games, string? Activity, string? EndOfMeeting,
    IReadOnlyList<UpcomingScoutsAtHomeActivity>? Activities, UpcomingMeetingStaffing? Staffing);

public interface IOsmUpcomingClient
{
    Task<IReadOnlyList<UpcomingScoutsActivity>> GetDashboardAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<UpcomingSummaryItem>> GetDashboardSummaryAsync(CancellationToken cancellationToken);
    Task<UpcomingActivityExtra?> GetDashboardExtraAsync(string type, string id, string kind, CancellationToken cancellationToken);
    Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingForFilesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingWithAtHomeAsync(CancellationToken cancellationToken);
    Task<UpcomingScoutsActivityDetail?> GetDetailAsync(string type, string id, CancellationToken cancellationToken);
    Task<UpcomingMeetingSchedule?> GetMeetingScheduleAsync(string id, CancellationToken cancellationToken);
    Task<UpcomingScoutsActivity?> FindUpcomingAsync(string type, string id, CancellationToken cancellationToken);
    Task<UpcomingScoutsActivity?> FindUpcomingForDownloadAsync(string type, string id, CancellationToken cancellationToken);
}

public sealed class OsmUpcomingClient(HttpClient httpClient, IOsmTokenClient tokens, IConfiguration configuration,
    ILogger<OsmUpcomingClient> logger) : IOsmUpcomingClient
{
    private static readonly SemaphoreSlim Limit = new(3, 3);
    private static readonly Uri BaseUri = new("https://www.onlinescoutmanager.co.uk/");

    public async Task CheckHealthAsync(CancellationToken cancellationToken)
    {
        var section = configuration["Osm:SectionId"];
        if (string.IsNullOrWhiteSpace(section) || !section.All(char.IsAsciiDigit))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        if (!await Limit.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);
        try
        {
            var token = await tokens.GetAccessTokenAsync(cancellationToken);
            using var terms = await GetAsync("api.php", new() { ["action"] = "getTerms" }, token, "health_terms", cancellationToken);
            if (terms.RootElement.ValueKind != JsonValueKind.Object ||
                !terms.RootElement.TryGetProperty(section, out var termList) || termList.ValueKind != JsonValueKind.Array)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
        }
        finally
        {
            Limit.Release();
        }
    }

    public async Task<IReadOnlyList<UpcomingScoutsActivity>> GetDashboardAsync(CancellationToken cancellationToken) =>
        (await GetDashboardSummaryAsync(cancellationToken)).Select(item => item.Activity).ToArray();

    public async Task<IReadOnlyList<UpcomingSummaryItem>> GetDashboardSummaryAsync(CancellationToken cancellationToken) =>
        (await LoadAsync(null, null, false, cancellationToken, summaryOnly: true)).Summary;

    public async Task<UpcomingActivityExtra?> GetDashboardExtraAsync(string type, string id, string kind, CancellationToken cancellationToken)
    {
        var item = (await GetDashboardSummaryAsync(cancellationToken)).FirstOrDefault(x => x.Activity.Type == type && x.Activity.Id == id);
        return item is null ? null : await GetDashboardExtraAsync(type, id, item.Term, kind, cancellationToken);
    }

    public async Task<UpcomingActivityExtra> GetDashboardExtraAsync(string type, string id, string term, string kind, CancellationToken cancellationToken)
    {
        var section = configuration["Osm:SectionId"];
        if (string.IsNullOrWhiteSpace(section) || !section.All(char.IsAsciiDigit))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        if (!await Limit.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);
        try
        {
            var token = await tokens.GetAccessTokenAsync(cancellationToken);
            if (kind == "badges" && type == "event")
            {
                using var badgesDocument = await GetAsync($"v3/events/event/{id}/badges", new(), token, "event_badges", cancellationToken);
                var root = badgesDocument.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("status", out var status) ||
                    status.ValueKind != JsonValueKind.True || !root.TryGetProperty("data", out var badges))
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                return new UpcomingActivityExtra(Badges: ReadBadges(badges, "event", "badgeLongName", "picture")
                    ?? throw new OsmTokenException(StatusCodes.Status502BadGateway));
            }
            if (kind == "at-home" && type == "event")
            {
                using var homeDocument = await GetAsync($"v3/events/event/{id}/basic_details", new(), token, "event_at_home", cancellationToken);
                var root = homeDocument.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("status", out var status) ||
                    status.ValueKind != JsonValueKind.True)
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                return new UpcomingActivityExtra(Enabled: NestedBoolean(root, "data", "extra", "at_home", "enabled")
                    ?? throw new OsmTokenException(StatusCodes.Status502BadGateway));
            }
            using var document = await GetDetailDocumentAsync(type, id, section, term, token, cancellationToken);
            var record = DetailRecord(document, type, id);
            return kind switch
            {
                "description" => new UpcomingActivityExtra(Description: OptionalText(record, type == "meeting" ? "notesforparents" : "publicnotes", 100_000),
                    StartTime: type == "meeting" ? Time(record, "starttime") : null,
                    EndTime: type == "meeting" ? Time(record, "endtime") : null),
                "at-home" when type == "meeting" => new UpcomingActivityExtra(Enabled: NestedBoolean(record, "config", "programmes_at_home", "enabled")
                    ?? throw new OsmTokenException(StatusCodes.Status502BadGateway)),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
        }
        finally
        {
            Limit.Release();
        }
    }

    public async Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingAsync(CancellationToken cancellationToken) =>
        (await LoadAsync(null, null, true, cancellationToken)).Activities;

    public async Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingForFilesAsync(CancellationToken cancellationToken) =>
        (await LoadAsync(null, null, false, cancellationToken)).Activities;

    public async Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingWithAtHomeAsync(CancellationToken cancellationToken) =>
        (await LoadAsync(null, null, false, cancellationToken, true)).Activities;

    public async Task<UpcomingScoutsActivityDetail?> GetDetailAsync(string type, string id, CancellationToken cancellationToken) =>
        (await LoadAsync(type, id, true, cancellationToken)).Detail;

    public async Task<UpcomingMeetingSchedule?> GetMeetingScheduleAsync(string id, CancellationToken cancellationToken)
    {
        var item = (await GetDashboardSummaryAsync(cancellationToken))
            .FirstOrDefault(x => x.Activity.Type == "meeting" && x.Activity.Id == id);
        return item is null ? null : await GetMeetingScheduleAsync(id, item.Term, cancellationToken);
    }

    public async Task<UpcomingMeetingSchedule> GetMeetingScheduleAsync(string id, string term, CancellationToken cancellationToken)
    {
        var section = configuration["Osm:SectionId"];
        if (string.IsNullOrWhiteSpace(section) || !section.All(char.IsAsciiDigit))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        if (!await Limit.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);
        try
        {
            var token = await tokens.GetAccessTokenAsync(cancellationToken);
            using var document = await GetDetailDocumentAsync("meeting", id, section, term, token, cancellationToken);
            var record = DetailRecord(document, "meeting", id);
            var preparation = OptionalText(record, "planning_notes", 100_000);
            var start = OptionalText(record, "prenotes", 100_000);
            var games = OptionalText(record, "games", 100_000);
            var activity = OptionalText(record, "activity_notes", 100_000);
            var end = OptionalText(record, "postnotes", 100_000);
            IReadOnlyList<UpcomingScoutsAtHomeActivity>? activities;
            var rateLimited = false;
            try
            {
                if (!record.TryGetProperty("activities", out var items) || items.ValueKind != JsonValueKind.Array)
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                var result = new List<UpcomingScoutsAtHomeActivity>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in items.EnumerateArray())
                {
                    var uniqueId = NumericId(item, "activity_unique_id");
                    if (!seen.Add(uniqueId))
                        throw new OsmTokenException(StatusCodes.Status502BadGateway);
                    result.Add(await GetProgrammeActivityAsync(NumericId(item, "activityid"), uniqueId, section, token, cancellationToken));
                }
                activities = result;
            }
            catch (OsmTokenException exception)
            {
                logger.LogWarning("OSM meeting activities are unavailable. Status: {StatusCode}", exception.StatusCode);
                rateLimited = exception.StatusCode == StatusCodes.Status429TooManyRequests;
                activities = null;
            }
            UpcomingMeetingStaffing? staffing;
            try
            {
                var leaderId = Required(record, "primary_leader_id");
                if (leaderId.Length > 20 || !leaderId.All(char.IsAsciiDigit))
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                var leaderNotes = OptionalText(record, "leaders", 100_000);
                var adultNotes = OptionalText(record, "notesforhelpingparents", 100_000);
                var adultsRequired = Count(record, "parentsrequired");
                var leaderNameAvailable = leaderId.All(c => c == '0');
                string? leaderName = null;
                if (!leaderNameAvailable && !rateLimited)
                {
                    try
                    {
                        using var users = await GetAsync("ext/members/contact/", new()
                        {
                            ["action"] = "getListOfMembers", ["sectionid"] = section, ["termid"] = term,
                            ["sort"] = "firstname"
                        },
                            token, "meeting_leader", cancellationToken);
                        leaderName = ReadMeetingLeaderName(users.RootElement, leaderId);
                        leaderNameAvailable = true;
                    }
                    catch (OsmTokenException exception)
                    {
                        logger.LogWarning("OSM meeting leader lookup is unavailable. Status: {StatusCode}, Reason: {Reason}",
                            exception.StatusCode, exception.FailureReason ?? "request_failed");
                    }
                }
                staffing = new UpcomingMeetingStaffing(leaderName, leaderNameAvailable, leaderNotes, adultsRequired, adultNotes);
            }
            catch (OsmTokenException exception)
            {
                logger.LogWarning("OSM meeting staffing is unavailable. Status: {StatusCode}", exception.StatusCode);
                staffing = null;
            }
            return new UpcomingMeetingSchedule(
                preparation, start, games, activity, end, activities, staffing);
        }
        finally
        {
            Limit.Release();
        }
    }

    private static string ReadMeetingLeaderName(JsonElement root, string leaderId)
    {
        static OsmTokenException Invalid(string reason) =>
            new(StatusCodes.Status502BadGateway, failureReason: reason);

        if (root.ValueKind != JsonValueKind.Object)
            throw Invalid("invalid_response");
        if (root.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.False)
            throw Invalid("unsuccessful_status");
        if (!root.TryGetProperty("items", out var members) || members.ValueKind != JsonValueKind.Array ||
            members.GetArrayLength() > 10_000)
            throw Invalid("invalid_members");
        JsonElement? leader = null;
        foreach (var member in members.EnumerateArray())
        {
            string memberId;
            try
            {
                memberId = NumericId(member, "scoutid");
            }
            catch (OsmTokenException)
            {
                throw Invalid("invalid_member_id");
            }
            if (memberId != leaderId) continue;
            if (leader is not null)
                throw Invalid("duplicate_leader");
            leader = member;
        }
        if (leader is null)
            throw Invalid("leader_not_listed");
        try
        {
            var item = leader.Value;
            string? NamePart(string field) => item.TryGetProperty(field, out _) ? OptionalText(item, field, 256) : null;
            var name = NamePart("full_name") ?? string.Join(' ', new[] { NamePart("firstname"), NamePart("lastname") }
                .Where(part => part is not null));
            if (string.IsNullOrWhiteSpace(name) || name.Length > 512 || name.Any(char.IsControl))
                throw Invalid("invalid_leader_name");
            return name;
        }
        catch (OsmTokenException exception) when (exception.FailureReason is null)
        {
            throw Invalid("invalid_leader_name");
        }
    }

    public async Task<UpcomingScoutsActivity?> FindUpcomingAsync(string type, string id, CancellationToken cancellationToken) =>
        (await LoadAsync(null, null, false, cancellationToken)).Activities.FirstOrDefault(x => x.Type == type && x.Id == id);

    public Task<UpcomingScoutsActivity?> FindUpcomingForDownloadAsync(string type, string id, CancellationToken cancellationToken) =>
        FindUpcomingAsync(type, id, cancellationToken);

    private async Task<(IReadOnlyList<UpcomingScoutsActivity> Activities, UpcomingScoutsActivityDetail? Detail, IReadOnlyList<UpcomingSummaryItem> Summary)> LoadAsync(
        string? selectedType, string? selectedId, bool includeEventBadges, CancellationToken cancellationToken, bool includeAtHome = false, bool summaryOnly = false)
    {
        var section = configuration["Osm:SectionId"];
        if (string.IsNullOrWhiteSpace(section) || !section.All(char.IsAsciiDigit))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        if (!await Limit.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);
        try
        {
            var token = await tokens.GetAccessTokenAsync(cancellationToken);
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "Europe/London").DateTime);
            using var terms = await GetAsync("api.php", new() { ["action"] = "getTerms" }, token, "terms", cancellationToken);
            if (terms.RootElement.ValueKind != JsonValueKind.Object ||
                !terms.RootElement.TryGetProperty(section, out var termList) || termList.ValueKind != JsonValueKind.Array)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            var termIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var term in termList.EnumerateArray())
            {
                var end = Date(term, "enddate");
                var id = Required(term, "termid");
                if (!id.All(char.IsAsciiDigit))
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                if (end >= today)
                    termIds.Add(id);
            }
            if (termIds.Count > 100)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            var results = new Dictionary<(string Type, string Id), (UpcomingScoutsActivity Activity, string Term, int? Leaders, int? YoungLeaders)>();
            foreach (var term in termIds)
            {
                using var meetings = await GetAsync("ext/programme/", new()
                {
                    ["action"] = "getProgrammeSummary", ["sectionid"] = section, ["termid"] = term, ["verbose"] = "1"
                }, token, "meetings", cancellationToken);
                await AddItemsAsync(meetings, "meeting", "eveningid", "title", "meetingdate", section, term, token,
                    today, selectedType, selectedId, results, cancellationToken, includeAtHome, summaryOnly);
                using var events = await GetAsync("ext/events/summary/", new()
                {
                    ["action"] = "get", ["sectionid"] = section, ["termid"] = term
                }, token, "events", cancellationToken);
                await AddItemsAsync(events, "event", "eventid", "name", "startdate_g", section, term, token,
                    today, selectedType, selectedId, results, cancellationToken, includeAtHome, summaryOnly);
            }
            UpcomingScoutsActivityDetail? detail = null;
            if (selectedType is not null && selectedId is not null &&
                results.TryGetValue((selectedType, selectedId), out var selected))
            {
                var (description, kitListId, limit, includesLeaders, bookingSettings, atHomeEnabled, atHome, atHomeUnavailable) = await GetDetailFieldsAsync(selectedType, selectedId, section, selected.Term, token, cancellationToken);
                selected.Activity = selected.Activity with { AtHomeEnabled = atHomeEnabled };
                results[(selectedType, selectedId)] = selected;
                var kitList = kitListId is null ? null : await GetKitListAsync(section, kitListId, token, cancellationToken);
                int? maximumAttendees = null;
                var limitUnavailable = false;
                if (selectedType == "event")
                {
                    if (limit is null || (limit > 0 && (includesLeaders is null ||
                        (includesLeaders == true && (selected.Leaders is null || selected.YoungLeaders is null)))))
                        limitUnavailable = true;
                    else if (limit > 0)
                        maximumAttendees = includesLeaders == true
                            ? (int)Math.Max(0L, (long)limit.Value - selected.Leaders!.Value - selected.YoungLeaders!.Value)
                            : limit;
                }
                detail = new UpcomingScoutsActivityDetail(selected.Activity, description, kitList, maximumAttendees, limitUnavailable, bookingSettings, atHome, atHomeUnavailable);
            }
            var rateLimited = false;
            if (includeEventBadges)
            {
                var eventIds = results.Keys
                    .Where(key => key.Type == "event" && (selectedType is null || (selectedType == key.Type && selectedId == key.Id)))
                    .ToArray();
                foreach (var batch in eventIds.Chunk(3))
                {
                    var badges = await Task.WhenAll(batch.Select(key => GetEventBadgesAsync(key.Id, token, cancellationToken)));
                    for (var index = 0; index < batch.Length; index++)
                    {
                        var entry = results[batch[index]];
                        var activity = entry.Activity with { Badges = badges[index].Badges };
                        results[batch[index]] = (activity, entry.Term, entry.Leaders, entry.YoungLeaders);
                        if (detail is not null && activity.Type == selectedType && activity.Id == selectedId)
                            detail = detail with { Activity = activity };
                    }
                    if (badges.Any(result => result.RateLimited))
                    {
                        rateLimited = true;
                        break;
                    }
                }
            }
            if (includeEventBadges && selectedType is null)
            {
                foreach (var key in results.Keys.ToArray())
                {
                    var entry = results[key];
                    try
                    {
                        if (rateLimited)
                        {
                            results[key] = (entry.Activity with { DescriptionUnavailable = true }, entry.Term, entry.Leaders, entry.YoungLeaders);
                            continue;
                        }
                        using var document = await GetDetailDocumentAsync(key.Type, key.Id, section, entry.Term, token, cancellationToken);
                        var record = DetailRecord(document, key.Type, key.Id);
                        var description = OptionalText(record, key.Type == "meeting" ? "notesforparents" : "publicnotes", 100_000);
                        results[key] = (entry.Activity with { Description = description }, entry.Term, entry.Leaders, entry.YoungLeaders);
                    }
                    catch (OsmTokenException exception)
                    {
                        logger.LogWarning("OSM activity description is unavailable. Type: {Type}, status: {StatusCode}", key.Type, exception.StatusCode);
                        rateLimited = exception.StatusCode == StatusCodes.Status429TooManyRequests;
                        results[key] = (entry.Activity with { DescriptionUnavailable = true }, entry.Term, entry.Leaders, entry.YoungLeaders);
                    }
                }
            }
            var summary = results.Values.OrderBy(x => x.Activity.Date).ThenBy(x => x.Activity.Type, StringComparer.Ordinal)
                .ThenBy(x => x.Activity.Id, StringComparer.Ordinal)
                .Select(x => new UpcomingSummaryItem(x.Activity, x.Term)).ToArray();
            return (summary.Select(x => x.Activity).ToArray(), detail, summary);
        }
        finally
        {
            Limit.Release();
        }
    }

    private async Task<JsonDocument> GetAsync(string path, Dictionary<string, string?> query, string token,
        string operation, CancellationToken cancellationToken)
    {
        var uri = QueryHelpers.AddQueryString(new Uri(BaseUri, path).ToString(), query);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var correlation = Guid.NewGuid();
        var timer = Stopwatch.StartNew();
        int? status = null;
        var outcome = "failure";
        string? retryAfter = null;
        logger.LogInformation("OSM request started: {CorrelationId} {Operation} {Method} {Attempt}", correlation, operation, "GET", 1);
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                retryAfter = response.StatusCode == HttpStatusCode.TooManyRequests ? response.Headers.RetryAfter?.ToString() : null;
                throw new OsmTokenException(response.StatusCode == HttpStatusCode.TooManyRequests
                    ? StatusCodes.Status429TooManyRequests : StatusCodes.Status502BadGateway, retryAfter,
                    response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500);
            }
            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            outcome = "success";
            return document;
        }
        catch (JsonException)
        {
            outcome = "invalid_response";
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        }
        catch (HttpRequestException)
        {
            outcome = "transport_error";
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            outcome = "timeout";
            throw new OsmTokenException(StatusCodes.Status504GatewayTimeout, transient: true);
        }
        catch (OperationCanceledException)
        {
            outcome = "cancelled";
            throw;
        }
        finally
        {
            logger.LogInformation("OSM request completed: {CorrelationId} {Operation} {Method} {Attempt} {StatusCode} {Outcome} {RetryAfter} {DurationMs}",
                correlation, operation, "GET", 1, status, outcome, retryAfter, timer.ElapsedMilliseconds);
        }
    }

    private async Task AddItemsAsync(JsonDocument document, string type, string idField, string titleField, string dateField,
        string section, string term, string token, DateOnly today, string? selectedType, string? selectedId,
        Dictionary<(string Type, string Id), (UpcomingScoutsActivity Activity, string Term, int? Leaders, int? YoungLeaders)> results, CancellationToken cancellationToken,
        bool includeAtHome, bool summaryOnly)
    {
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        foreach (var item in items.EnumerateArray())
        {
            var id = Required(item, idField);
            var title = Required(item, titleField);
            var date = Date(item, dateField);
            if (!id.All(char.IsAsciiDigit))
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            if (date < today)
                continue;

            var startTime = Time(item, "starttime");
            var endTime = Time(item, "endtime");
            bool? atHomeEnabled = null;
            if (type == "meeting" && ((!summaryOnly && startTime is null) || includeAtHome))
            {
                using var details = await GetAsync("ext/programme/", new()
                {
                    ["action"] = "getProgramme", ["sectionid"] = section, ["termid"] = term, ["eveningid"] = id
                }, token, "meeting_details", cancellationToken);
                if (details.RootElement.ValueKind != JsonValueKind.Object ||
                    !details.RootElement.TryGetProperty("items", out var detailItems) ||
                    detailItems.ValueKind != JsonValueKind.Array)
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                var matching = detailItems.EnumerateArray().Where(x => Required(x, "eveningid") == id).ToArray();
                if (matching.Length != 1)
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                if (startTime is null)
                {
                    startTime = Time(matching[0], "starttime");
                    endTime = Time(matching[0], "endtime");
                }
                if (includeAtHome)
                    atHomeEnabled = NestedBoolean(matching[0], "config", "programmes_at_home", "enabled");
            }
            else if (type == "event" && includeAtHome)
            {
                using var details = await GetAsync($"v3/events/event/{id}/basic_details", new(), token, "event_at_home", cancellationToken);
                var rootDetails = details.RootElement;
                if (rootDetails.ValueKind != JsonValueKind.Object || !rootDetails.TryGetProperty("status", out var status) ||
                    status.ValueKind != JsonValueKind.True)
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                atHomeEnabled = NestedBoolean(rootDetails, "data", "extra", "at_home", "enabled");
            }

            var required = Count(item, type == "meeting" ? "parentsrequired" : "rota_required");
            var accepted = Count(item, type == "meeting" ? "parentsattendingcount" : "rota_accepted");
            bool? needsHelpers = required.HasValue && accepted.HasValue ? accepted.Value < required.Value : null;
            var badges = type == "meeting" && item.TryGetProperty("badges", out var meetingBadges) &&
                meetingBadges.ValueKind != JsonValueKind.Null
                ? ReadBadges(meetingBadges, "meeting", "name", "img") : null;
            var endDate = type == "event" ? EventEndDate(item) : null;
            if (endDate < date)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            int? durationDays = endDate.HasValue ? endDate.Value.DayNumber - date.DayNumber + 1 : null;
            var selectedEvent = type == "event" && selectedType == type && selectedId == id;
            results[(type, id)] = (new UpcomingScoutsActivity(id, type, title, date, startTime, endTime, needsHelpers, badges, durationDays, atHomeEnabled, HelpersRequired: required),
                term, selectedEvent ? Count(item, "yes_leaders") : null, selectedEvent ? Count(item, "yes_yls") : null);
        }
    }

    private async Task<(string? Description, string? KitListId, int? Limit, bool? IncludesLeaders, UpcomingScoutsBookingSettings? BookingSettings, bool? AtHomeEnabled, UpcomingScoutsAtHome? AtHome, bool AtHomeUnavailable)> GetDetailFieldsAsync(string type, string id, string section, string term, string token,
        CancellationToken cancellationToken)
    {
        using var document = await GetDetailDocumentAsync(type, id, section, term, token, cancellationToken);
        var root = document.RootElement;
        var record = DetailRecord(document, type, id);

        var description = OptionalText(record, type == "meeting" ? "notesforparents" : "publicnotes", 100_000);
        string? kitListId = null;
        UpcomingScoutsBookingSettings? bookingSettings = null;
        if (type == "event")
        {
            if (!record.TryGetProperty("kit_list_collection_id", out var value))
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            if (value.ValueKind != JsonValueKind.Null)
            {
                var idText = Required(record, "kit_list_collection_id");
                if (idText.Length > 20 || !idText.All(char.IsAsciiDigit))
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                if (idText.Any(c => c != '0'))
                    kitListId = idText;
            }
            var deadlineAvailable = record.TryGetProperty("confdate", out var deadlineValue);
            DateOnly? deadline = null;
            if (deadlineAvailable && deadlineValue.ValueKind != JsonValueKind.Null)
            {
                if (deadlineValue.ValueKind != JsonValueKind.String)
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
                var text = deadlineValue.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                        throw new OsmTokenException(StatusCodes.Status502BadGateway);
                    deadline = parsed;
                }
            }
            bookingSettings = new UpcomingScoutsBookingSettings(deadline, deadlineAvailable, OptionalBoolean(record, "allowchanges"));
        }
        var atHomeEnabled = type == "meeting" ? NestedBoolean(record, "config", "programmes_at_home", "enabled")
            : NestedBoolean(root, "data", "at_home", "enabled");
        UpcomingScoutsAtHome? atHome = null;
        var atHomeUnavailable = false;
        if (atHomeEnabled == true)
        {
            try
            {
                atHome = await GetAtHomeAsync(record, type, section, token, cancellationToken);
            }
            catch (OsmTokenException exception)
            {
                logger.LogWarning("OSM at-home activities are unavailable. Status: {StatusCode}", exception.StatusCode);
                atHomeUnavailable = true;
            }
        }
        return (description, kitListId, type == "event" ? Count(record, "attendancelimit") : null,
            type == "event" ? OptionalBoolean(record, "limitincludesleaders") : null, bookingSettings,
            atHomeEnabled, atHome, atHomeUnavailable);
    }

    private Task<JsonDocument> GetDetailDocumentAsync(string type, string id, string section, string term, string token,
        CancellationToken cancellationToken) => type == "meeting"
            ? GetAsync("ext/programme/", new()
            {
                ["action"] = "getProgramme", ["sectionid"] = section, ["termid"] = term, ["eveningid"] = id
            }, token, "meeting_details", cancellationToken)
            : GetAsync($"v3/events/event/{id}/summary", new(), token, "event_details", cancellationToken);

    private static JsonElement DetailRecord(JsonDocument document, string type, string id)
    {
        JsonElement record;
        var root = document.RootElement;
        if (type == "meeting")
        {
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("items", out var items) ||
                items.ValueKind != JsonValueKind.Array)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            var matches = items.EnumerateArray().Where(x => Required(x, "eveningid") == id).ToArray();
            if (matches.Length != 1)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            record = matches[0];
        }
        else
        {
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("status", out var status) ||
                status.ValueKind != JsonValueKind.True || !root.TryGetProperty("meta", out var meta) ||
                meta.ValueKind != JsonValueKind.Object || !meta.TryGetProperty("event", out record) ||
                record.ValueKind != JsonValueKind.Object || Required(record, "eventid") != id)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
        }

        return record;
    }

    private async Task<UpcomingScoutsAtHome> GetAtHomeAsync(JsonElement record, string type, string section, string token,
        CancellationToken cancellationToken)
    {
        if (!record.TryGetProperty(type == "meeting" ? "config" : "extra", out var container) ||
            container.ValueKind != JsonValueKind.Object ||
            !container.TryGetProperty(type == "meeting" ? "programmes_at_home" : "at_home", out var settings) ||
            settings.ValueKind != JsonValueKind.Object)
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        var introduction = OptionalText(settings, "introduction", 100_000);
        if (!record.TryGetProperty("activities", out var activities) || activities.ValueKind != JsonValueKind.Array)
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        HashSet<string>? selected = null;
        if (type == "event")
        {
            if (!settings.TryGetProperty("activities", out var selectedItems) || selectedItems.ValueKind != JsonValueKind.Array)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            selected = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in selectedItems.EnumerateArray())
            {
                var uniqueId = NumericId(value);
                if (!selected.Add(uniqueId))
                    throw new OsmTokenException(StatusCodes.Status502BadGateway);
            }
        }
        var result = new List<UpcomingScoutsAtHomeActivity>();
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var activity in activities.EnumerateArray())
        {
            if (activity.ValueKind != JsonValueKind.Object)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            var uniqueId = NumericId(activity, "activity_unique_id");
            if (type == "meeting")
            {
                var enabled = OptionalBoolean(activity, "programmes_at_home");
                if (enabled is null) throw new OsmTokenException(StatusCodes.Status502BadGateway);
                if (!enabled.Value) continue;
            }
            else if (!selected!.Contains(uniqueId))
                continue;
            if (!found.Add(uniqueId))
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            var activityId = NumericId(activity, type == "meeting" ? "activityid" : "activity_id");
            result.Add(await GetProgrammeActivityAsync(activityId, uniqueId, section, token, cancellationToken));
        }
        if (selected is not null && !selected.SetEquals(found))
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        return new UpcomingScoutsAtHome(introduction, result);
    }

    private async Task<UpcomingScoutsAtHomeActivity> GetProgrammeActivityAsync(string activityId, string uniqueId,
        string section, string token, CancellationToken cancellationToken)
    {
        using var document = await GetAsync("ext/programme/activities/", new()
        {
            ["action"] = "getActivity", ["id"] = activityId, ["version"] = "0", ["section"] = "scouts",
            ["sectionid"] = section, ["activity_unique_id"] = uniqueId
        }, token, "programme_activity", cancellationToken);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("details", out var details) ||
            details.ValueKind != JsonValueKind.Object || NumericId(details, "id") != uniqueId ||
            NumericId(details, "activityid") != activityId)
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        return new UpcomingScoutsAtHomeActivity(uniqueId, Required(details, "title"),
            OptionalText(details, "description", 100_000), OptionalText(details, "resources", 100_000),
            OptionalText(details, "instructions", 100_000));
    }

    private static string NumericId(JsonElement value)
    {
        var id = value.ValueKind switch
        {
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => value.GetString(),
            _ => null
        };
        if (string.IsNullOrEmpty(id) || id.Length > 20 || !id.All(char.IsAsciiDigit) || id.All(c => c == '0'))
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        return id;
    }

    private static string NumericId(JsonElement value, string field) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(field, out var property)
            ? NumericId(property) : throw new OsmTokenException(StatusCodes.Status502BadGateway);

    private async Task<UpcomingScoutsKitList> GetKitListAsync(string section, string kitListId, string token,
        CancellationToken cancellationToken)
    {
        using var document = await GetAsync($"v3/kit/{section}/event", new(), token, "event_kit_list", cancellationToken);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("status", out var status) ||
            status.ValueKind != JsonValueKind.True || !root.TryGetProperty("data", out var items) ||
            items.ValueKind != JsonValueKind.Array || !root.TryGetProperty("meta", out var meta) ||
            meta.ValueKind != JsonValueKind.Object || !meta.TryGetProperty("collections", out var collections) ||
            collections.ValueKind != JsonValueKind.Array)
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        var matches = collections.EnumerateArray().Where(x => Required(x, "id") == kitListId).ToArray();
        if (matches.Length != 1 || Required(matches[0], "section_id") != section ||
            Required(matches[0], "associated_type") != "event")
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        var name = Required(matches[0], "name");
        var instructions = OptionalText(matches[0], "instructions", 100_000);
        var result = new List<UpcomingScoutsKitItem>();
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("collection_items", out var memberships) ||
                memberships.ValueKind != JsonValueKind.Array)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            var selected = memberships.EnumerateArray().Where(x => Required(x, "collection_id") == kitListId).ToArray();
            if (selected.Length == 0)
                continue;
            if (selected.Length != 1 || Required(selected[0], "item_id") != Required(item, "id") ||
                Required(item, "associated_type") != "event" ||
                (Required(item, "section_id") != "0" && Required(item, "section_id") != section))
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            var quantity = Count(selected[0], "quantity");
            if (!quantity.HasValue || quantity.Value < 1)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            result.Add(new UpcomingScoutsKitItem(Required(item, "heading"), Required(item, "name"),
                OptionalText(item, "description", 10_000), quantity.Value));
        }
        return new UpcomingScoutsKitList(name, instructions, result);
    }

    private static string? OptionalText(JsonElement record, string field, int maxLength)
    {
        if (!record.TryGetProperty(field, out var value))
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        if (value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String || value.GetString()!.Length > maxLength)
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static DateOnly? EventEndDate(JsonElement item)
    {
        foreach (var field in new[] { "enddate_g", "enddate" })
        {
            if (!item.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null ||
                (value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString())))
                continue;
            if (value.ValueKind != JsonValueKind.String ||
                !DateOnly.TryParseExact(value.GetString(), ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy"],
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var endDate))
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            return endDate;
        }
        return null;
    }

    private async Task<(IReadOnlyList<UpcomingScoutsBadge>? Badges, bool RateLimited)> GetEventBadgesAsync(
        string id, string token, CancellationToken cancellationToken)
    {
        try
        {
            using var document = await GetAsync($"v3/events/event/{id}/badges", new(), token, "event_badges", cancellationToken);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("status", out var status) ||
                status.ValueKind != JsonValueKind.True || !root.TryGetProperty("data", out var badges))
            {
                logger.LogWarning("OSM event badge response is invalid or access was denied.");
                return (null, false);
            }
            return (ReadBadges(badges, "event", "badgeLongName", "picture"), false);
        }
        catch (OsmTokenException exception)
        {
            logger.LogWarning("OSM event badges are unavailable (status {StatusCode}).", exception.StatusCode);
            return (null, exception.StatusCode == StatusCodes.Status429TooManyRequests);
        }
    }

    private IReadOnlyList<UpcomingScoutsBadge>? ReadBadges(JsonElement badges, string type, string nameField, string imageField)
    {
        if (badges.ValueKind != JsonValueKind.Array)
        {
            logger.LogWarning("OSM {ActivityType} badge list has an invalid format.", type);
            return null;
        }

        var result = new List<UpcomingScoutsBadge>();
        foreach (var badge in badges.EnumerateArray())
        {
            if (badge.ValueKind != JsonValueKind.Object ||
                !badge.TryGetProperty(nameField, out var nameValue) || nameValue.ValueKind != JsonValueKind.String ||
                !badge.TryGetProperty(imageField, out var imageValue) || imageValue.ValueKind != JsonValueKind.String)
            {
                logger.LogWarning("OSM {ActivityType} badge has an invalid format.", type);
                continue;
            }

            var name = nameValue.GetString();
            var image = imageValue.GetString();
            const string prefix = "/sites/onlinescoutmanager.co.uk/badge_images/";
            if (string.IsNullOrWhiteSpace(name) || name.Length > 200 || name.Any(char.IsControl) ||
                string.IsNullOrWhiteSpace(image) ||
                !Uri.TryCreate(new Uri("https://oymcdn.co.uk/"), image, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps || uri.IdnHost != "oymcdn.co.uk" || !uri.IsDefaultPort ||
                !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
                !uri.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal))
            {
                logger.LogWarning("OSM {ActivityType} badge has an invalid name or image URL.", type);
                continue;
            }

            var filename = uri.AbsolutePath[prefix.Length..];
            if (filename.Length is 0 or > 200 || filename.Contains("..", StringComparison.Ordinal) ||
                !filename.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-') ||
                !new[] { ".png", ".jpg", ".jpeg", ".webp" }.Any(extension => filename.EndsWith(extension, StringComparison.OrdinalIgnoreCase)))
            {
                logger.LogWarning("OSM {ActivityType} badge image path is invalid.", type);
                continue;
            }
            result.Add(new UpcomingScoutsBadge(name.Trim(), uri.AbsoluteUri));
        }
        return result.Distinct().ToArray();
    }

    private static string? Time(JsonElement item, string field)
    {
        if (!item.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null ||
            (value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString())))
            return null;
        if (value.ValueKind != JsonValueKind.String ||
            !TimeOnly.TryParseExact(value.GetString(), ["HH:mm:ss", "HH:mm"], CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var time))
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        return time.ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    private static int? Count(JsonElement item, string field)
    {
        if (!item.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null ||
            (value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString())))
            return null;
        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count < 0)
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        return count;
    }

    private bool? NestedBoolean(JsonElement item, params string[] path)
    {
        for (var index = 0; index < path.Length - 1; index++)
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                logger.LogWarning("OSM at-home availability has an invalid structure.");
                return null;
            }
            if (!item.TryGetProperty(path[index], out item) || item.ValueKind == JsonValueKind.Null)
                return null;
        }
        if (item.ValueKind != JsonValueKind.Object)
        {
            logger.LogWarning("OSM at-home availability has an invalid structure.");
            return null;
        }
        try
        {
            return OptionalBoolean(item, path[^1]);
        }
        catch (OsmTokenException)
        {
            logger.LogWarning("OSM at-home availability has an invalid value.");
            return null;
        }
    }

    private static bool? OptionalBoolean(JsonElement item, string field)
    {
        if (!item.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind == JsonValueKind.True) return true;
        if (value.ValueKind == JsonValueKind.False) return false;
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
        return text switch
        {
            "1" or "true" => true,
            "0" or "false" => false,
            _ => throw new OsmTokenException(StatusCodes.Status502BadGateway)
        };
    }

    private static DateOnly Date(JsonElement item, string field)
    {
        if (!DateOnly.TryParseExact(Required(item, field), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var value))
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        return value;
    }

    private static string Required(JsonElement item, string field)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(field, out var value))
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(text) || text.Length > 512 || text.Any(char.IsControl))
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        return text;
    }
}
