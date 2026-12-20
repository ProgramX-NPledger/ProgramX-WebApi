namespace ProgramX.Domain.Scouts;

public static class ScoutsActivityTypes
{
    public const string Meeting = "meeting";
    public const string Event = "event";

    public static bool IsValid(string? type) => type is Meeting or Event;
}

public sealed record ScoutsAttachment(string Id, string Name, string ContentType, long SizeBytes);

public sealed record ScoutsActivity(
    string Id,
    string Type,
    string Title,
    string? Description,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    string? BackgroundColor,
    bool? LocationAvailable,
    string? KitListName,
    DateOnly? ConfirmationDeadline,
    bool? NeedsHelpers,
    bool? AtHomeEnabled,
    IReadOnlyList<ScoutsAttachment> Attachments);

public sealed record ScoutsActivityQuery(DateTimeOffset? From, DateTimeOffset? To, int Offset = 0, int Limit = 20);

public sealed record ScoutsActivityPage(IReadOnlyList<ScoutsActivity> Items, int Offset, int Limit, bool HasMore);

public sealed class ScoutsFile : IAsyncDisposable
{
    private readonly IAsyncDisposable? _owner;

    public ScoutsFile(Stream content, string fileName, string contentType, long? length, IAsyncDisposable? owner = null)
    {
        Content = content;
        FileName = fileName;
        ContentType = contentType;
        Length = length;
        _owner = owner;
    }

    public Stream Content { get; }
    public string FileName { get; }
    public string ContentType { get; }
    public long? Length { get; }

    public async ValueTask DisposeAsync()
    {
        await Content.DisposeAsync();
        if (_owner is not null)
        {
            await _owner.DisposeAsync();
        }
    }
}
