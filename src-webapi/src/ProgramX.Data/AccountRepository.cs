using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Data;

public sealed class AccountRepository : IAccountRepository
{
    private readonly UserManager<Account> _users;

    public AccountRepository(UserManager<Account> users)
    {
        _users = users;
    }

    public async Task<IReadOnlyCollection<Account>> GetAccountsAsync(CancellationToken cancellationToken)
    {
        return await _users.Users.AsNoTracking().ToListAsync(cancellationToken);
    }

    public Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return _users.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public Task<Account?> GetByUserNameAsync(string userName, CancellationToken cancellationToken)
    {
        return _users.Users.AsNoTracking().SingleOrDefaultAsync(
            x => x.UserName == userName,
            cancellationToken);
    }
}
