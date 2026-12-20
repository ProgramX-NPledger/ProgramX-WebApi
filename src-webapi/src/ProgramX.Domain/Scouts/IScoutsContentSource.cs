namespace ProgramX.Domain.Scouts;

public interface IScoutsContentSource
{
    /// <summary>Returns every publicly approved activity starting within [from, to). Order is not guaranteed.</summary>
    Task<IReadOnlyList<ScoutsActivity>> ListActivitiesAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<ScoutsActivity?> GetActivityAsync(string type, string id, CancellationToken cancellationToken);

    Task<ScoutsFile?> OpenAttachmentAsync(string type, string id, string attachmentId, CancellationToken cancellationToken);
}
