using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using ProgramX.Domain.Scouts;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Platform.Osm;

/// <summary>
/// Reads publicly approved meetings, events and attachments from OSM on demand. Nothing is persisted or cached.
/// Endpoints and field names come from the unofficial community OSM API reference and must be confirmed with OSM.
/// </summary>
public sealed partial class OsmScoutsContentSource : IScoutsContentSource
{
    private readonly IOsmApiClient _osm;
    private readonly OsmOptions _options;
    private readonly TimeZoneInfo _zone;
    private readonly HashSet<string> _allowedContentTypes;
    private readonly HashSet<string> _approvedMeetings;
    private readonly HashSet<string> _approvedEvents;

    public OsmScoutsContentSource(IOsmApiClient osm, IOptions<OsmOptions> options, TimeZoneInfo sectionTimeZone)
    {
        _osm = osm;
        _options = options.Value;
        _zone = sectionTimeZone;
        _allowedContentTypes = new HashSet<string>(_options.AllowedAttachmentContentTypes, StringComparer.OrdinalIgnoreCase);
        _approvedMeetings = new HashSet<string>(_options.Publication.ApprovedMeetingIds, StringComparer.Ordinal);
        _approvedEvents = new HashSet<string>(_options.Publication.ApprovedEventIds, StringComparer.Ordinal);
    }

    public async Task<IReadOnlyList<ScoutsActivity>> ListActivitiesAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        if (_approvedMeetings.Count == 0 && _approvedEvents.Count == 0)
        {
            return [];
        }

        var fromDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(from, _zone).DateTime);
        var toDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(to, _zone).DateTime);
        var termIds = await GetTermIdsAsync(fromDate, toDate, cancellationToken);

        var tasks = new List<Task<ScoutsActivity?>>();
        var seen = new HashSet<string>();
        foreach (var termId in termIds)
        {
            if (_approvedMeetings.Count > 0)
            {
                using var summary = await _osm.GetJsonAsync("ProgrammeSummary",
                    $"/ext/programme/?action=getProgrammeSummary&sectionid={Q(_options.SectionId)}&termid={Q(termId)}", cancellationToken);
                foreach (var item in Items(summary.RootElement))
                {
                    var id = OsmJson.Str(OsmJson.Prop(item, "eveningid"));
                    var date = OsmJson.Date(OsmJson.Str(OsmJson.Prop(item, "meetingdate")));
                    if (id is not null && date is { } d && d >= fromDate && d <= toDate
                        && _approvedMeetings.Contains(id) && seen.Add("meeting:" + id))
                    {
                        tasks.Add(BuildMeetingAsync(id, cancellationToken));
                    }
                }
            }

            if (_approvedEvents.Count > 0)
            {
                using var summary = await _osm.GetJsonAsync("EventSummary",
                    $"/ext/events/summary/?action=get&sectionid={Q(_options.SectionId)}&termid={Q(termId)}", cancellationToken);
                foreach (var item in Items(summary.RootElement))
                {
                    var id = OsmJson.Str(OsmJson.Prop(item, "eventid"));
                    var date = OsmJson.Date(OsmJson.Str(OsmJson.Prop(item, "startdate_g")));
                    if (id is not null && date is { } d && d >= fromDate && d <= toDate
                        && _approvedEvents.Contains(id) && seen.Add("event:" + id))
                    {
                        tasks.Add(BuildEventAsync(id, RotaHint(item), cancellationToken));
                    }
                }
            }
        }

        var results = await Task.WhenAll(tasks);
        return results.Where(x => x is not null).Select(x => x!).ToList();
    }

    public async Task<ScoutsActivity?> GetActivityAsync(string type, string id, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        return await ResolveAsync(type, id, cancellationToken) is { } resolved ? resolved.Activity : null;
    }

    public async Task<ScoutsFile?> OpenAttachmentAsync(string type, string id, string attachmentId, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var resolved = await ResolveAsync(type, id, cancellationToken);
        if (resolved is null || !resolved.Files.TryGetValue(attachmentId, out var file))
        {
            return null;
        }

        var query = type == ScoutsActivityTypes.Meeting
            ? $"/ext/mymember/programme/leader_resources/?action=get&id={Q(id)}&section_id={Q(_options.SectionId)}&path={Q(file.Path)}"
            : $"/ext/mymember/events/leader_resources/?action=get&id={Q(id)}&event_id={Q(id)}&section_id={Q(_options.SectionId)}&path={Q(file.Path)}";

        var download = await _osm.GetDownloadAsync("AttachmentDownload", query, cancellationToken);
        if (!string.Equals(download.ContentType, file.ContentType, StringComparison.OrdinalIgnoreCase))
        {
            await download.DisposeAsync();
            throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse);
        }
        return new ScoutsFile(download.Content, file.Name, file.ContentType, file.SizeBytes, download);
    }

    private async Task<ResolvedActivity?> ResolveAsync(string type, string id, CancellationToken cancellationToken)
    {
        if (type == ScoutsActivityTypes.Meeting && _approvedMeetings.Contains(id))
        {
            var activity = await BuildMeetingAsync(id, cancellationToken);
            return activity is null ? null : new ResolvedActivity(activity, await ReadManifestAsync(type, id, cancellationToken));
        }
        if (type == ScoutsActivityTypes.Event && _approvedEvents.Contains(id))
        {
            var activity = await BuildEventAsync(id, await FindRotaHintAsync(id, cancellationToken), cancellationToken);
            return activity is null ? null : new ResolvedActivity(activity, await ReadManifestAsync(type, id, cancellationToken));
        }
        return null;
    }

    private async Task<ScoutsActivity?> BuildMeetingAsync(string id, CancellationToken cancellationToken)
    {
        using var document = await _osm.GetJsonAsync("ProgrammeDetail",
            $"/ext/programme/?action=getProgramme&sectionid={Q(_options.SectionId)}&eveningid={Q(id)}", cancellationToken);
        var item = Items(document.RootElement).FirstOrDefault(x => OsmJson.Str(OsmJson.Prop(x, "eveningid")) == id);
        if (item.ValueKind != JsonValueKind.Object || OsmJson.Bool(OsmJson.Prop(item, "soft_deleted")) == true)
        {
            return null;
        }

        var title = OsmJson.PlainText(OsmJson.Str(OsmJson.Prop(item, "title")), 200);
        var date = OsmJson.Date(OsmJson.Str(OsmJson.Prop(item, "meetingdate")));
        var start = OsmJson.Time(OsmJson.Str(OsmJson.Prop(item, "starttime")));
        if (title is null || date is null || start is null)
        {
            return null;
        }

        var end = OsmJson.Time(OsmJson.Str(OsmJson.Prop(item, "endtime")));
        var manifest = await ReadManifestAsync(ScoutsActivityTypes.Meeting, id, cancellationToken);

        bool? needsHelpers = null;
        if (OsmJson.Int(OsmJson.Prop(item, "parentsrequired")) is { } required
            && OsmJson.Prop(item, "help") is { ValueKind: JsonValueKind.Array } help)
        {
            // Only the count is used; helper identities are never read.
            needsHelpers = required > help.GetArrayLength();
        }

        return new ScoutsActivity(
            id, ScoutsActivityTypes.Meeting, title,
            OsmJson.PlainText(OsmJson.Str(OsmJson.Prop(item, "notesforparents"))),
            ToOffset(date.Value, start.Value),
            end is null ? null : ToOffset(date.Value, end.Value),
            OsmJson.Colour(OsmJson.Str(OsmJson.Prop(item, "colour")) ?? OsmJson.Str(OsmJson.Path(item, "config", "colour"))),
            LocationAvailable(OsmJson.Prop(item, "location")),
            null,
            null,
            needsHelpers,
            OsmJson.Bool(OsmJson.Path(item, "config", "at_home", "enabled")),
            manifest.Values.Select(x => x.ToAttachment()).OrderBy(x => x.Name, StringComparer.Ordinal).ToList());
    }

    private async Task<ScoutsActivity?> BuildEventAsync(string id, (int? Required, int? Accepted) rota, CancellationToken cancellationToken)
    {
        using var details = await _osm.GetJsonAsync("EventDetail", $"/v3/events/event/{Q(id)}/basic_details", cancellationToken);
        var data = OsmJson.Prop(details.RootElement, "data");
        var onPortal = OsmJson.Bool(OsmJson.Path(details.RootElement, "meta", "has_parent_portal"));
        if (data is null || data.Value.ValueKind != JsonValueKind.Object || onPortal != true)
        {
            return null;
        }

        var title = OsmJson.PlainText(OsmJson.Str(OsmJson.Prop(data.Value, "name")), 200);
        var startDate = OsmJson.Date(OsmJson.Str(OsmJson.Prop(data.Value, "start_date")));
        var startTime = OsmJson.Time(OsmJson.Str(OsmJson.Prop(data.Value, "start_time")));
        if (title is null || startDate is null || startTime is null)
        {
            return null;
        }

        var endDate = OsmJson.Date(OsmJson.Str(OsmJson.Prop(data.Value, "end_date")));
        var endTime = OsmJson.Time(OsmJson.Str(OsmJson.Prop(data.Value, "end_time")));

        using var portal = await _osm.GetJsonAsync("EventParentPortal", $"/v3/events/event/{Q(id)}/parent_portal", cancellationToken);
        var deadline = OsmJson.Date(OsmJson.Str(OsmJson.Path(portal.RootElement, "data", "confirmation_deadline")));
        var kitName = KitListName(portal.RootElement);
        var manifest = await ReadManifestAsync(ScoutsActivityTypes.Event, id, cancellationToken);

        bool? needsHelpers = rota.Required is { } required && rota.Accepted is { } accepted ? required > accepted : null;

        return new ScoutsActivity(
            id, ScoutsActivityTypes.Event, title,
            OsmJson.PlainText(OsmJson.Str(OsmJson.Path(data.Value, "extra", "at_home", "introduction"))),
            ToOffset(startDate.Value, startTime.Value),
            endDate is not null && endTime is not null ? ToOffset(endDate.Value, endTime.Value) : null,
            OsmJson.Colour(OsmJson.Str(OsmJson.Prop(data.Value, "colour"))),
            LocationAvailable(OsmJson.Prop(data.Value, "location")),
            kitName,
            deadline,
            needsHelpers,
            OsmJson.Bool(OsmJson.Path(data.Value, "extra", "at_home", "enabled")),
            manifest.Values.Select(x => x.ToAttachment()).OrderBy(x => x.Name, StringComparer.Ordinal).ToList());
    }

    private async Task<Dictionary<string, ManifestFile>> ReadManifestAsync(string type, string id, CancellationToken cancellationToken)
    {
        var query = type == ScoutsActivityTypes.Meeting
            ? $"/ext/mymember/programme/leader_resources/?action=manifest&id={Q(id)}&section_id={Q(_options.SectionId)}"
            : $"/ext/mymember/events/leader_resources/?action=manifest&id={Q(id)}&event_id={Q(id)}&section_id={Q(_options.SectionId)}";
        using var document = await _osm.GetJsonAsync(type == ScoutsActivityTypes.Meeting ? "MeetingFiles" : "EventFiles", query, cancellationToken);

        if (OsmJson.Bool(OsmJson.Prop(document.RootElement, "status")) == false
            || OsmJson.Path(document.RootElement, "data", "manifest") is not { } manifest)
        {
            throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse);
        }

        var files = new Dictionary<string, ManifestFile>(StringComparer.Ordinal);
        var entries = manifest.ValueKind switch
        {
            JsonValueKind.Object => manifest.EnumerateObject().Select(x => x.Value),
            JsonValueKind.Array => manifest.EnumerateArray(),
            _ => throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse)
        };

        foreach (var entry in entries)
        {
            var path = OsmJson.Str(OsmJson.Prop(entry, "path"));
            var mime = OsmJson.Str(OsmJson.Prop(entry, "mime"));
            var bytes = OsmJson.Long(OsmJson.Prop(entry, "bytes"));
            // Files whose type or size cannot be verified are withheld rather than published.
            if (string.IsNullOrWhiteSpace(path) || mime is null || !_allowedContentTypes.Contains(mime)
                || bytes is not > 0 || bytes > _options.MaxDownloadBytes)
            {
                continue;
            }

            var name = OsmJson.SafeFileName(OsmJson.Str(OsmJson.Prop(entry, "name")) ?? path);
            var attachmentId = EncodeId(path);
            files[attachmentId] = new ManifestFile(attachmentId, path, name, mime.ToLowerInvariant(), bytes.Value);
        }
        return files;
    }

    private async Task<IReadOnlyList<string>> GetTermIdsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        using var document = await _osm.GetJsonAsync("Terms", "/ext/generic/startup/?action=getDataPayload", cancellationToken);
        if (FindProperty(document.RootElement, "terms", 0) is not { ValueKind: JsonValueKind.Object } terms
            || !terms.TryGetProperty(_options.SectionId, out var sectionTerms)
            || sectionTerms.ValueKind != JsonValueKind.Array)
        {
            throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse);
        }

        var ids = new List<string>();
        foreach (var term in sectionTerms.EnumerateArray())
        {
            var id = OsmJson.Str(OsmJson.Prop(term, "termid"));
            var start = OsmJson.Date(OsmJson.Str(OsmJson.Prop(term, "startdate")));
            var end = OsmJson.Date(OsmJson.Str(OsmJson.Prop(term, "enddate")));
            if (id is not null && start is not null && end is not null && start <= to && end >= from)
            {
                ids.Add(id);
            }
        }
        return ids;
    }

    private async Task<(int? Required, int? Accepted)> FindRotaHintAsync(string id, CancellationToken cancellationToken)
    {
        using var summary = await _osm.GetJsonAsync("EventSummary",
            $"/ext/events/summary/?action=get&sectionid={Q(_options.SectionId)}", cancellationToken);
        var item = Items(summary.RootElement).FirstOrDefault(x => OsmJson.Str(OsmJson.Prop(x, "eventid")) == id);
        return item.ValueKind == JsonValueKind.Object ? RotaHint(item) : (null, null);
    }

    private static (int? Required, int? Accepted) RotaHint(JsonElement item) =>
        (OsmJson.Int(OsmJson.Prop(item, "rota_required")), OsmJson.Int(OsmJson.Prop(item, "rota_accepted")));

    private static string? KitListName(JsonElement root)
    {
        var collectionId = OsmJson.Str(OsmJson.Path(root, "data", "kit_list_collection_id"));
        if (collectionId is null || OsmJson.Path(root, "meta", "kit_list_collections") is not { ValueKind: JsonValueKind.Array } collections)
        {
            return null;
        }

        foreach (var collection in collections.EnumerateArray())
        {
            if (OsmJson.Str(OsmJson.Prop(collection, "id")) == collectionId)
            {
                // OSM suffixes the name with the item count, e.g. "Sleepovers (12)".
                return OsmJson.PlainText(ItemCountSuffix().Replace(OsmJson.Str(OsmJson.Prop(collection, "name")) ?? string.Empty, string.Empty), 200);
            }
        }
        return null;
    }

    // Only whether a location exists is exposed; the text and coordinates are never read.
    private static bool? LocationAvailable(JsonElement? location) => location switch
    {
        null => null,
        { ValueKind: JsonValueKind.Null } => false,
        { ValueKind: JsonValueKind.String } e => !string.IsNullOrWhiteSpace(e.GetString()),
        _ => null
    };

    private static IEnumerable<JsonElement> Items(JsonElement root) =>
        OsmJson.Prop(root, "items") is { ValueKind: JsonValueKind.Array } items ? items.EnumerateArray() : [];

    private static JsonElement? FindProperty(JsonElement element, string name, int depth)
    {
        if (depth > 4 || element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        if (element.TryGetProperty(name, out var found))
        {
            return found;
        }
        foreach (var property in element.EnumerateObject())
        {
            if (FindProperty(property.Value, name, depth + 1) is { } nested)
            {
                return nested;
            }
        }
        return null;
    }

    private DateTimeOffset ToOffset(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        // Skipped (spring-forward) local times are shifted to the first valid instant rather than guessed.
        if (_zone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }
        return new DateTimeOffset(local, _zone.GetUtcOffset(local));
    }

    private void EnsureConfigured()
    {
        if (!_options.IsConfigured)
        {
            throw new ScoutsContentException(ScoutsFailureKind.NotConfigured);
        }
    }

    private static string Q(string value) => Uri.EscapeDataString(value);

    internal static string EncodeId(string path) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(path)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [GeneratedRegex("\\s*\\(\\d+\\)\\s*$")]
    private static partial Regex ItemCountSuffix();

    private sealed record ManifestFile(string Id, string Path, string Name, string ContentType, long SizeBytes)
    {
        public ScoutsAttachment ToAttachment() => new(Id, Name, ContentType, SizeBytes);
    }

    private sealed record ResolvedActivity(ScoutsActivity Activity, Dictionary<string, ManifestFile> Files);
}
