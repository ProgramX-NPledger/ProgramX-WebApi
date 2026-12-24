using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using ProgramX.Api.Osm;

namespace ProgramX.Api.Scouts;

/// <summary>One upcoming event or meeting, represented by its local calendar date.</summary>
public sealed record UpcomingScoutsActivity(string Id, string Type, string Title, DateOnly Date);

public interface IOsmUpcomingClient
{
    Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingAsync(CancellationToken cancellationToken);
}

public sealed class OsmUpcomingClient(HttpClient httpClient, IOsmTokenClient tokens, IConfiguration configuration,
    ILogger<OsmUpcomingClient> logger) : IOsmUpcomingClient
{
    private static readonly SemaphoreSlim Limit = new(3, 3);
    private static readonly Uri BaseUri = new("https://www.onlinescoutmanager.co.uk/");

    public async Task<IReadOnlyList<UpcomingScoutsActivity>> GetUpcomingAsync(CancellationToken cancellationToken)
    {
        var section = configuration["Osm:SectionId"];
        if (string.IsNullOrWhiteSpace(section) || !section.All(char.IsAsciiDigit))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        if (!await Limit.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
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
            var results = new Dictionary<(string Type, string Id), UpcomingScoutsActivity>();
            foreach (var term in termIds)
            {
                using var meetings = await GetAsync("ext/programme/", new()
                {
                    ["action"] = "getProgrammeSummary", ["sectionid"] = section, ["termid"] = term
                }, token, "meetings", cancellationToken);
                AddItems(meetings, "meeting", "eveningid", "title", "meetingdate", today, results);
                using var events = await GetAsync("ext/events/summary/", new()
                {
                    ["action"] = "get", ["sectionid"] = section, ["termid"] = term
                }, token, "events", cancellationToken);
                AddItems(events, "event", "eventid", "name", "startdate_g", today, results);
            }
            return results.Values.OrderBy(x => x.Date).ThenBy(x => x.Type, StringComparer.Ordinal)
                .ThenBy(x => x.Id, StringComparer.Ordinal).ToArray();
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
                    ? StatusCodes.Status429TooManyRequests : StatusCodes.Status502BadGateway, retryAfter);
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
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            outcome = "timeout";
            throw new OsmTokenException(StatusCodes.Status504GatewayTimeout);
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

    private static void AddItems(JsonDocument document, string type, string idField, string titleField, string dateField,
        DateOnly today, Dictionary<(string Type, string Id), UpcomingScoutsActivity> results)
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
            if (date >= today)
                results[(type, id)] = new UpcomingScoutsActivity(id, type, title, date);
        }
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
