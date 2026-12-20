using ProgramX.Model;

namespace ProgramX.Domain;

public interface IServiceCatalogRepository
{
    Task<IReadOnlyCollection<ServiceCatalogEntry>> GetAllAsync(CancellationToken cancellationToken);
    Task<ServiceCatalogEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task UpdateAsync(ServiceCatalogEntry service, CancellationToken cancellationToken);
}
