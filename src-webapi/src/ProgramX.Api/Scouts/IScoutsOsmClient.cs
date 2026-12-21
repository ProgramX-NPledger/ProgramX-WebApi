using ProgramX.Contract;

namespace ProgramX.Api.Scouts;

public interface IScoutsOsmClient
{
    Task<IReadOnlyCollection<ScoutsActivityDto>> GetActivitiesAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken);

    Task<ScoutsActivityDto?> GetActivityAsync(
        string type,
        string id,
        CancellationToken cancellationToken);

    Task<ScoutsAttachmentResult?> GetAttachmentAsync(
        string type,
        string id,
        string attachmentId,
        CancellationToken cancellationToken);
}

public sealed record ScoutsAttachmentResult(byte[] Content, string ContentType, string FileName);
