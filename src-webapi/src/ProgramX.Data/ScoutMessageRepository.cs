using Microsoft.EntityFrameworkCore;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Data;

public sealed class ScoutMessageRepository(ProgramXDbContext db) : IScoutMessageRepository
{
    public async Task<IReadOnlyList<ScoutMessage>> GetActiveAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.ScoutMessages.AsNoTracking()
            .Where(message => !message.IsDeleted && (message.ExpiresAt == null || message.ExpiresAt > now))
            .OrderByDescending(message => message.PostedAt).ThenByDescending(message => message.Id)
            .ToListAsync(cancellationToken);

    public async Task<ScoutMessagePage> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.ScoutMessages.AsNoTracking().Where(message => !message.IsDeleted);
        var count = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(message => message.PostedAt).ThenByDescending(message => message.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new ScoutMessagePage(items, count);
    }

    public async Task<ScoutMessage?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await db.ScoutMessages.AsNoTracking().SingleOrDefaultAsync(message => message.Id == id && !message.IsDeleted, cancellationToken);

    public async Task AddAsync(ScoutMessage message, CancellationToken cancellationToken)
    {
        db.ScoutMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> SoftDeleteAsync(IReadOnlyCollection<Guid> ids, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var messages = await db.ScoutMessages.Where(message => !message.IsDeleted && ids.Contains(message.Id)).ToListAsync(cancellationToken);
        if (messages.Count != ids.Count)
            return false;
        foreach (var message in messages)
        {
            message.IsDeleted = true;
            message.DeletedAt = now;
            message.DeletedByUserId = userId;
        }
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
