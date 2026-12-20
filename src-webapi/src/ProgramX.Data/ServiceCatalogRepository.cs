using Microsoft.EntityFrameworkCore;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Data;

public sealed class ServiceCatalogRepository : IServiceCatalogRepository
{
    private readonly ProgramXDbContext _db;

    public ServiceCatalogRepository(ProgramXDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyCollection<ServiceCatalogEntry>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _db.ServiceCatalogEntries
            .AsNoTracking()
            .OrderBy(x => x.DisplayOrder)
            .ToListAsync(cancellationToken);
    }

    public Task<ServiceCatalogEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return _db.ServiceCatalogEntries.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task UpdateAsync(ServiceCatalogEntry service, CancellationToken cancellationToken)
    {
        _db.ServiceCatalogEntries.Update(service);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
