using ProgramX.Model;

namespace ProgramX.Domain;

public sealed record ScoutMessagePage(IReadOnlyList<ScoutMessage> Items, int TotalCount);

public interface IScoutMessageRepository
{
    Task<IReadOnlyList<ScoutMessage>> GetActiveAsync(DateTimeOffset now, CancellationToken cancellationToken);
    Task<ScoutMessagePage> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<ScoutMessage?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(ScoutMessage message, CancellationToken cancellationToken);
    Task<bool> SoftDeleteAsync(IReadOnlyCollection<Guid> ids, Guid userId, DateTimeOffset now, CancellationToken cancellationToken);
}
