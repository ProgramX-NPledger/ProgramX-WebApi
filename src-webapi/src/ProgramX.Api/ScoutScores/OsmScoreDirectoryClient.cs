using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using ProgramX.Api.Osm;

namespace ProgramX.Api.ScoutScores;

public sealed class OsmScoreDirectoryClient(
    HttpClient httpClient,
    IOsmTokenClient tokens,
    IConfiguration configuration,
    TimeProvider clock,
    ILogger<OsmScoreDirectoryClient> logger) : IOsmScoreDirectoryClient
{
    private static readonly Uri BaseUri = new("https://www.onlinescoutmanager.co.uk/");
    private static readonly SemaphoreSlim Limit = new(3, 3);

    public async Task<IReadOnlyList<OsmScoreTerm>> GetTermsAsync(CancellationToken cancellationToken)
    {
        var sectionId = GetSectionId();
        using var document = await GetDocumentAsync(
            "api.php",
            new Dictionary<string, string?> { ["action"] = "getTerms" },
            "score_terms",
            cancellationToken);

        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty(sectionId, out var terms) ||
            terms.ValueKind != JsonValueKind.Array ||
            terms.GetArrayLength() > 100)
            throw new OsmTokenException(StatusCodes.Status502BadGateway);

        var result = new List<OsmScoreTerm>();
        foreach (var term in terms.EnumerateArray())
        {
            var id = Required(term, "termid");
            var name = Optional(term, "name") ?? Optional(term, "termname");
            var start = RequiredDate(term, "startdate");
            var end = RequiredDate(term, "enddate");
            if (!IsIdentifier(id) || string.IsNullOrWhiteSpace(name) || name.Length > 128 || start > end)
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            result.Add(new OsmScoreTerm(id, name, start, end));
        }

        return result.OrderBy(term => term.StartDate).ThenBy(term => term.Id, StringComparer.Ordinal).ToArray();
    }

    public async Task<IReadOnlyList<OsmScoreMember>> GetMembersAsync(CancellationToken cancellationToken)
    {
        var sectionId = GetSectionId();
        var terms = await GetTermsAsync(cancellationToken);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var term = terms.FirstOrDefault(item => item.StartDate <= today && today <= item.EndDate)
            ?? terms.OrderByDescending(item => item.StartDate).FirstOrDefault()
            ?? throw new OsmTokenException(StatusCodes.Status502BadGateway, failureReason: "no_osm_terms");
        using var document = await GetDocumentAsync(
            "ext/members/contact/",
            new Dictionary<string, string?>
            {
                ["action"] = "getListOfMembers",
                ["sectionid"] = sectionId,
                ["termid"] = term.Id,
                ["sort"] = "firstname"
            },
            "score_members",
            cancellationToken);

        try
        {
            return ParseMembers(document.RootElement);
        }
        catch (OsmTokenException exception) when (
            exception.StatusCode == StatusCodes.Status502BadGateway && exception.FailureReason is null)
        {
            throw new OsmTokenException(
                StatusCodes.Status502BadGateway,
                failureReason: "invalid_member_response");
        }
    }

    public async Task<IReadOnlyList<OsmScoreAttendance>> GetAttendanceAsync(
        OsmScoreTerm term, DateOnly date, CancellationToken cancellationToken)
    {
        var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        using var document = await GetDocumentAsync(
            "ext/members/attendance/",
            new Dictionary<string, string?>
            {
                ["action"] = "get", ["sectionid"] = GetSectionId(), ["termid"] = term.Id,
                ["section"] = "scouts", ["nototal"] = "true"
            }, "score_attendance", cancellationToken);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("meetings", out var meetings) || meetings.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array ||
            items.GetArrayLength() > 10000)
            throw new OsmTokenException(StatusCodes.Status502BadGateway, failureReason: "attendance_register_unavailable");
        if (!meetings.TryGetProperty(dateText, out _))
            throw new ScoutScoreValidationException("No OSM meeting was found for that date.");

        var result = new List<OsmScoreAttendance>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                throw InvalidMemberResponse("invalid_attendance_member");
            var patrolId = MemberField(item, "patrolid");
            if (!long.TryParse(patrolId, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var patrol))
                throw InvalidMemberResponse("invalid_attendance_patrol");
            if (patrol <= 0)
                continue;
            var startText = MemberField(item, "startdate");
            var endText = MemberField(item, "enddate");
            if (startText is null ||
                !DateOnly.TryParseExact(startText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
                (endText is not null && !DateOnly.TryParseExact(endText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
                throw InvalidMemberResponse("invalid_attendance_dates");
            if (date < start || (endText is not null && date > DateOnly.ParseExact(endText, "yyyy-MM-dd", CultureInfo.InvariantCulture)))
                continue;
            var id = MemberField(item, "scoutid");
            var name = MemberField(item, "full_name") ?? string.Join(' ', new[] { MemberField(item, "firstname"), MemberField(item, "lastname") }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            var patrolName = MemberField(item, "patrol");
            if (id is null || !IsIdentifier(id) || !ids.Add(id) || string.IsNullOrWhiteSpace(name) || name.Length > 256 ||
                string.IsNullOrWhiteSpace(patrolName) || patrolName.Length > 128)
                throw InvalidMemberResponse("invalid_attendance_member");
            var mark = MemberField(item, dateText);
            if (mark is not (null or "Yes" or "No" or "Absent"))
                throw InvalidMemberResponse("invalid_attendance_mark");
            result.Add(new OsmScoreAttendance(new OsmScoreMember(id, name, patrolId!, ScoutScorePatrolName.Normalize(patrolName)), mark));
        }
        return result.OrderBy(row => row.Member.Id, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<OsmScoreMember> ParseMembers(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw InvalidMemberResponse("invalid_member_list");
        if (root.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.False)
        {
            if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object &&
                error.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String &&
                code.GetString() == "access-error-3")
                throw new OsmTokenException(StatusCodes.Status403Forbidden, failureReason: "osm_member_access_denied");
            throw InvalidMemberResponse("osm_member_request_rejected");
        }
        if (!root.TryGetProperty("items", out var members) ||
            members.ValueKind != JsonValueKind.Array ||
            members.GetArrayLength() > 10000)
            throw InvalidMemberResponse("invalid_member_list");

        var result = new List<OsmScoreMember>();
        foreach (var member in members.EnumerateArray())
        {
            if (member.ValueKind != JsonValueKind.Object)
                throw InvalidMemberResponse("invalid_member_entry");
            bool? active;
            try
            {
                active = OptionalBoolean(member, "active");
            }
            catch (OsmTokenException)
            {
                throw InvalidMemberResponse("invalid_member_active");
            }
            if (active is null)
                throw InvalidMemberResponse("invalid_member_active");
            if (!active.Value || MemberField(member, "enddate") is not null)
                continue;
            var patrolId = MemberField(member, "patrolid");
            var patrolName = MemberField(member, "patrol");
            if (!long.TryParse(patrolId, NumberStyles.None, CultureInfo.InvariantCulture, out var numericPatrolId) ||
                numericPatrolId <= 0 || string.IsNullOrWhiteSpace(patrolName))
                continue;
            var id = MemberField(member, "scoutid");
            if (id is null || !IsIdentifier(id))
                throw InvalidMemberResponse("invalid_member_id");
            var firstName = MemberField(member, "firstname");
            var lastName = MemberField(member, "lastname");
            var name = MemberField(member, "full_name") ??
                string.Join(' ', new[] { firstName, lastName }.Where(part => !string.IsNullOrWhiteSpace(part)));
            if (string.IsNullOrWhiteSpace(name) || name.Length > 256 || name.Any(char.IsControl))
                throw InvalidMemberResponse("invalid_member_name");
            if (patrolName.Length > 128 || patrolName.Any(char.IsControl))
                throw InvalidMemberResponse("invalid_member_patrol");
            patrolName = ScoutScorePatrolName.Normalize(patrolName);
            if (string.IsNullOrWhiteSpace(patrolName))
                throw InvalidMemberResponse("invalid_member_patrol");
            result.Add(new OsmScoreMember(id, name, patrolId!, patrolName));
        }

        return result.OrderBy(member => member.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(member => member.Id, StringComparer.Ordinal).ToArray();
    }

    private static string? MemberField(JsonElement member, string field)
    {
        if (!member.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => throw InvalidMemberResponse($"invalid_member_field_{field}")
        };
        if (text is null)
            return null;
        if (text.Length > 512 || text.Any(char.IsControl))
            throw InvalidMemberResponse($"invalid_member_field_{field}");
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static OsmTokenException InvalidMemberResponse(string reason) =>
        new(StatusCodes.Status502BadGateway, failureReason: reason);

    private string GetSectionId()
    {
        var sectionId = configuration["Osm:SectionId"];
        return !string.IsNullOrWhiteSpace(sectionId) && IsIdentifier(sectionId)
            ? sectionId
            : throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
    }

    private async Task<JsonDocument> GetDocumentAsync(
        string path,
        Dictionary<string, string?> query,
        string operation,
        CancellationToken cancellationToken)
    {
        if (!await Limit.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);

        try
        {
            var token = await tokens.GetAccessTokenAsync(cancellationToken);
            var uri = QueryHelpers.AddQueryString(new Uri(BaseUri, path).ToString(), query);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var correlationId = Guid.NewGuid();
            var timer = Stopwatch.StartNew();
            int? statusCode = null;
            string? retryAfter = null;
            var outcome = "failure";
            logger.LogInformation("OSM request started: {CorrelationId} {Operation} {Method} {Attempt}",
                correlationId, operation, "GET", 1);
            try
            {
                using var response = await httpClient.SendAsync(request, cancellationToken);
                statusCode = (int)response.StatusCode;
                if (!response.IsSuccessStatusCode)
                {
                    retryAfter = response.StatusCode == HttpStatusCode.TooManyRequests
                        ? response.Headers.RetryAfter?.ToString()
                        : null;
                    throw new OsmTokenException(
                        response.StatusCode switch
                        {
                            HttpStatusCode.TooManyRequests => StatusCodes.Status429TooManyRequests,
                            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => StatusCodes.Status403Forbidden,
                            _ => StatusCodes.Status502BadGateway
                        },
                        retryAfter,
                        response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500,
                        FailureReason(response));
                }

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                outcome = "success";
                return document;
            }
            catch (JsonException)
            {
                outcome = "invalid_response";
                throw new OsmTokenException(StatusCodes.Status502BadGateway, failureReason: "invalid_json");
            }
            catch (HttpRequestException)
            {
                outcome = "transport_error";
                throw new OsmTokenException(
                    StatusCodes.Status503ServiceUnavailable, transient: true, failureReason: "transport_error");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                outcome = "timeout";
                throw new OsmTokenException(
                    StatusCodes.Status504GatewayTimeout, transient: true, failureReason: "timeout");
            }
            catch (OperationCanceledException)
            {
                outcome = "cancelled";
                throw;
            }
            finally
            {
                logger.LogInformation(
                    "OSM request completed: {CorrelationId} {Operation} {Method} {Attempt} {StatusCode} {Outcome} {RetryAfter} {DurationMs}",
                    correlationId, operation, "GET", 1, statusCode, outcome, retryAfter, timer.ElapsedMilliseconds);
            }
        }
        finally
        {
            Limit.Release();
        }
    }

    private static DateOnly RequiredDate(JsonElement item, string field)
    {
        var text = Required(item, field);
        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new OsmTokenException(StatusCodes.Status502BadGateway);
    }

    private static string Required(JsonElement item, string field) =>
        Optional(item, field) ?? throw new OsmTokenException(StatusCodes.Status502BadGateway);

    private static string? Optional(JsonElement item, string field)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(field, out var value) ||
            value.ValueKind == JsonValueKind.Null)
            return null;
        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
        return !string.IsNullOrWhiteSpace(text) && text.Length <= 512 && !text.Any(char.IsControl)
            ? text
            : throw new OsmTokenException(StatusCodes.Status502BadGateway);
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

    private static bool IsIdentifier(string value) =>
        value.Length is > 0 and <= 32 && value.All(char.IsAsciiDigit);

    private static string FailureReason(HttpResponseMessage response)
    {
        var reason = $"upstream_http_{(int)response.StatusCode}";
        if (response.StatusCode != HttpStatusCode.MethodNotAllowed)
            return reason;

        var allowedMethods = GetAllowedMethods(response)
            .Order(StringComparer.Ordinal)
            .ToArray();
        return allowedMethods.Length == 0
            ? reason
            : $"{reason}_allow_{string.Join("_", allowedMethods)}";
    }

    private static IEnumerable<string> GetAllowedMethods(HttpResponseMessage response)
    {
        var values = new List<string>();
        if (response.Headers.TryGetValues("Allow", out var responseHeaderValues))
            values.AddRange(responseHeaderValues);
        if (response.Content is not null &&
            response.Content.Headers.TryGetValues("Allow", out var contentHeaderValues))
            values.AddRange(contentHeaderValues);

        return values.SelectMany(value => value.Split(','))
            .Select(method => method.Trim().ToLowerInvariant())
            .Where(method => method.Length > 0 && method.All(char.IsAsciiLetter));
    }
}
