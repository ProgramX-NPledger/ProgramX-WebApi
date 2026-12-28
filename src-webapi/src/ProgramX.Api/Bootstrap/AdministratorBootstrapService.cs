using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Api.Bootstrap;

public enum BootstrapResult
{
    Created,
    AlreadyExists,
    InvalidInput,
    DatabaseUnsupported
}

public interface IAdministratorBootstrapService
{
    Task<BootstrapResult> CreateAsync(string username, string? email, string? password, CancellationToken cancellationToken);
}

public sealed class AdministratorBootstrapService(
    ProgramXDbContext db,
    UserManager<Account> users,
    RoleManager<IdentityRole<Guid>> roles) : IAdministratorBootstrapService
{
    public async Task<BootstrapResult> CreateAsync(
        string username, string? email, string? password, CancellationToken cancellationToken)
    {
        if (!db.Database.IsRelational())
        {
            return BootstrapResult.DatabaseUnsupported;
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            if (await users.Users.AnyAsync(cancellationToken))
            {
                return BootstrapResult.AlreadyExists;
            }

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email)
                || !new EmailAddressAttribute().IsValid(email)
                || string.IsNullOrEmpty(password) || !PasswordPolicy.IsValid(password))
            {
                return BootstrapResult.InvalidInput;
            }

            foreach (var roleName in new[] { ProgramXConstants.AdminRole, ProgramXConstants.NormalRole, ProgramXConstants.ScoutingRole })
            {
                if (!await roles.RoleExistsAsync(roleName))
                {
                    var roleResult = await roles.CreateAsync(new IdentityRole<Guid>
                    {
                        Id = Guid.NewGuid(),
                        Name = roleName,
                        NormalizedName = roleName.ToUpperInvariant()
                    });
                    if (!roleResult.Succeeded)
                    {
                        throw new InvalidOperationException($"Could not create bootstrap role: {string.Join("; ", roleResult.Errors.Select(error => error.Description))}");
                    }
                }
            }

            var account = new Account
            {
                Id = Guid.NewGuid(),
                UserName = username,
                Email = email,
                EmailConfirmed = true,
                Status = ProgramXConstants.ActiveStatus
            };
            var created = await users.CreateAsync(account, password);
            if (!created.Succeeded)
            {
                return BootstrapResult.InvalidInput;
            }

            var assigned = await users.AddToRoleAsync(account, ProgramXConstants.AdminRole);
            if (!assigned.Succeeded)
            {
                throw new InvalidOperationException($"Could not assign bootstrap administrator role: {string.Join("; ", assigned.Errors.Select(error => error.Description))}");
            }
            var scoutingAssigned = await users.AddToRoleAsync(account, ProgramXConstants.ScoutingRole);
            if (!scoutingAssigned.Succeeded)
            {
                throw new InvalidOperationException($"Could not assign bootstrap administrator scouting role: {string.Join("; ", scoutingAssigned.Errors.Select(error => error.Description))}");
            }

            await transaction.CommitAsync(cancellationToken);
            return BootstrapResult.Created;
        });
    }
}
