using ProgramX.Model;

namespace ProgramX.Domain;

public interface IAccountRepository
{
    Task<IReadOnlyCollection<Account>> GetAccountsAsync(CancellationToken cancellationToken);
    Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Account?> GetByUserNameAsync(string userName, CancellationToken cancellationToken);
}
