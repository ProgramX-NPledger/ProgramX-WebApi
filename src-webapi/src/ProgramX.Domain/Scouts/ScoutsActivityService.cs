namespace ProgramX.Domain.Scouts;

public sealed class ScoutsActivityService
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;
    public const int DefaultDaysBefore = 90;
    public const int DefaultDaysAfter = 365;
    public static readonly TimeSpan MaxRange = TimeSpan.FromDays(731);

    private readonly IScoutsContentSource _source;
    private readonly TimeProvider _time;
    private readonly TimeZoneInfo _sectionTimeZone;

    public ScoutsActivityService(IScoutsContentSource source, TimeProvider time, TimeZoneInfo sectionTimeZone)
    {
        _source = source;
        _time = time;
        _sectionTimeZone = sectionTimeZone;
    }

    public async Task<ScoutsActivityPage> ListAsync(ScoutsActivityQuery query, CancellationToken cancellationToken)
    {
        if (query.Offset < 0)
        {
            throw new ScoutsValidationException("offset must be 0 or greater.");
        }
        if (query.Limit is < 1 or > MaxLimit)
        {
            throw new ScoutsValidationException($"limit must be between 1 and {MaxLimit}.");
        }

        var now = TimeZoneInfo.ConvertTime(_time.GetUtcNow(), _sectionTimeZone);
        var from = query.From ?? now.AddDays(-DefaultDaysBefore);
        var to = query.To ?? now.AddDays(DefaultDaysAfter);
        if (from >= to)
        {
            throw new ScoutsValidationException("from must be earlier than to.");
        }
        if (to - from > MaxRange)
        {
            throw new ScoutsValidationException("The requested range must not exceed two years.");
        }

        var activities = await _source.ListActivitiesAsync(from, to, cancellationToken);
        var ordered = activities
            .Where(x => x.StartsAt >= from && x.StartsAt < to)
            .OrderByDescending(x => x.StartsAt)
            .ThenBy(x => x.Type, StringComparer.Ordinal)
            .ThenBy(x => x.Id, StringComparer.Ordinal)
            .Skip(query.Offset)
            .Take(query.Limit + 1)
            .ToList();

        var hasMore = ordered.Count > query.Limit;
        return new ScoutsActivityPage(ordered.Take(query.Limit).ToList(), query.Offset, query.Limit, hasMore);
    }

    public Task<ScoutsActivity?> GetAsync(string type, string id, CancellationToken cancellationToken)
    {
        ValidateReference(type, id);
        return _source.GetActivityAsync(type, id, cancellationToken);
    }

    public Task<ScoutsFile?> OpenAttachmentAsync(string type, string id, string attachmentId, CancellationToken cancellationToken)
    {
        ValidateReference(type, id);
        if (string.IsNullOrWhiteSpace(attachmentId) || attachmentId.Length > 512)
        {
            throw new ScoutsValidationException("attachmentId is invalid.");
        }
        return _source.OpenAttachmentAsync(type, id, attachmentId, cancellationToken);
    }

    private static void ValidateReference(string type, string id)
    {
        if (!ScoutsActivityTypes.IsValid(type))
        {
            throw new ScoutsValidationException("type must be 'meeting' or 'event'.");
        }
        if (string.IsNullOrWhiteSpace(id) || id.Length > 32 || !id.All(char.IsAsciiDigit))
        {
            throw new ScoutsValidationException("id is invalid.");
        }
    }
}
