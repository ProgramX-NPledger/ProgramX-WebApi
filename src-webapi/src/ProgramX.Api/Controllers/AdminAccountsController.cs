using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProgramX.Contract;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/admin/accounts")]
[Authorize(Roles = ProgramXConstants.AdminRole)]
public sealed class AdminAccountsController : ControllerBase
{
    private readonly UserManager<Account> _users;
    private readonly RoleManager<IdentityRole<Guid>> _roles;

    public AdminAccountsController(
        UserManager<Account> users,
        RoleManager<IdentityRole<Guid>> roles)
    {
        _users = users;
        _roles = roles;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var accounts = await _users.Users.AsNoTracking().ToListAsync(cancellationToken);
        var dtos = new List<AccountDto>();
        foreach (var account in accounts)
        {
            var roles = await _users.GetRolesAsync(account);
            var role = roles.Contains(ProgramXConstants.AdminRole) ? ProgramXConstants.AdminRole : ProgramXConstants.NormalRole;
            dtos.Add(new AccountDto(account.Id, account.UserName ?? string.Empty, account.Email ?? string.Empty, role, account.Status, roles.Contains(ProgramXConstants.ScoutsRole)));
        }
        return Ok(new { accounts = dtos });
    }

    [HttpPost]
    public async Task<IActionResult> Provision([FromBody] ProvisionAccountRequest request)
    {
        if (request is null
            || !Regex.IsMatch(request.Username, @"^[A-Za-z0-9_.-]{3,64}$")
            || string.IsNullOrWhiteSpace(request.Email)
            || !PasswordPolicy.IsValid(request.Password))
        {
            return ErrorResponseFactory.Create(
                422,
                ProgramXConstants.ErrorCodes.ValidationError,
                "Username, email, and password do not meet account requirements.");
        }

        if (await _users.FindByNameAsync(request.Username) is not null)
        {
            return ErrorResponseFactory.Create(409, ProgramXConstants.ErrorCodes.Conflict, "The username is already in use.");
        }

        var account = new Account
        {
            Id = Guid.NewGuid(),
            UserName = request.Username,
            Email = request.Email,
            EmailConfirmed = true,
            Status = ProgramXConstants.ActiveStatus
        };
        var created = await _users.CreateAsync(account, request.Password);
        if (!created.Succeeded)
        {
            return ErrorResponseFactory.Create(
                422,
                ProgramXConstants.ErrorCodes.ValidationError,
                "The account could not be created.",
                created.Errors.Select(x => x.Description).ToArray());
        }

        await EnsureRoleAsync(ProgramXConstants.NormalRole);
        await _users.AddToRoleAsync(account, ProgramXConstants.NormalRole);
        var dto = new AccountDto(account.Id, account.UserName!, account.Email!, ProgramXConstants.NormalRole, account.Status, false);
        return StatusCode(201, new ProvisionAccountResponse(dto));
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateAccountStatusRequest request)
    {
        var account = await _users.FindByIdAsync(id.ToString());
        if (account is null)
        {
            return ErrorResponseFactory.Create(404, ProgramXConstants.ErrorCodes.NotFound, "The account was not found.");
        }
        if (request is null
            || (request.Status != ProgramXConstants.ActiveStatus && request.Status != ProgramXConstants.SuspendedStatus))
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "Status must be Active or Suspended.");
        }

        account.Status = request.Status;
        var updated = await _users.UpdateAsync(account);
        if (!updated.Succeeded)
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "The account status could not be updated.");
        }
        var roles = await _users.GetRolesAsync(account);
        var role = roles.Contains(ProgramXConstants.AdminRole) ? ProgramXConstants.AdminRole : ProgramXConstants.NormalRole;
        return Ok(new { account = new AccountDto(account.Id, account.UserName ?? string.Empty, account.Email ?? string.Empty, role, account.Status, roles.Contains(ProgramXConstants.ScoutsRole)) });
    }

    [HttpPatch("{id:guid}/role")]
    public async Task<IActionResult> UpdateRole(Guid id, [FromBody] UpdateAccountRoleRequest request)
    {
        var account = await _users.FindByIdAsync(id.ToString());
        if (account is null)
        {
            return ErrorResponseFactory.Create(404, ProgramXConstants.ErrorCodes.NotFound, "The account was not found.");
        }
        if (request is null || (request.Role != ProgramXConstants.AdminRole && request.Role != ProgramXConstants.NormalRole))
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "Role must be admin or normal.");
        }

        await EnsureRoleAsync(request.Role);
        var currentRoles = await _users.GetRolesAsync(account);
        if (!currentRoles.Contains(request.Role))
        {
            var added = await _users.AddToRoleAsync(account, request.Role);
            if (!added.Succeeded)
            {
                return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "The account role could not be updated.");
            }
        }
        var oldRoles = currentRoles.Where(role =>
            (role == ProgramXConstants.AdminRole || role == ProgramXConstants.NormalRole) && role != request.Role).ToArray();
        if (oldRoles.Length > 0)
        {
            var removed = await _users.RemoveFromRolesAsync(account, oldRoles);
            if (!removed.Succeeded)
            {
                return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "The account role could not be updated.");
            }
        }

        return Ok(new { account = new AccountDto(account.Id, account.UserName ?? string.Empty, account.Email ?? string.Empty, request.Role, account.Status, currentRoles.Contains(ProgramXConstants.ScoutsRole)) });
    }

    [HttpPatch("{id:guid}/scouts-role")]
    public async Task<IActionResult> UpdateScoutsRole(Guid id, [FromBody] UpdateScoutsRoleRequest request)
    {
        var account = await _users.FindByIdAsync(id.ToString());
        if (account is null)
        {
            return ErrorResponseFactory.Create(404, ProgramXConstants.ErrorCodes.NotFound, "The account was not found.");
        }
        if (request?.Enabled is null)
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "Scouts role selection is required.");
        }

        var currentRoles = await _users.GetRolesAsync(account);
        var hasScoutsRole = currentRoles.Contains(ProgramXConstants.ScoutsRole);
        var enabled = request.Enabled.Value;
        if (enabled != hasScoutsRole)
        {
            if (enabled)
            {
                await EnsureRoleAsync(ProgramXConstants.ScoutsRole);
            }
            var result = enabled
                ? await _users.AddToRoleAsync(account, ProgramXConstants.ScoutsRole)
                : await _users.RemoveFromRoleAsync(account, ProgramXConstants.ScoutsRole);
            if (!result.Succeeded)
            {
                return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "The Scouts role could not be updated.");
            }
        }
        var role = currentRoles.Contains(ProgramXConstants.AdminRole) ? ProgramXConstants.AdminRole : ProgramXConstants.NormalRole;
        return Ok(new { account = new AccountDto(account.Id, account.UserName ?? string.Empty, account.Email ?? string.Empty, role, account.Status, enabled) });
    }

    private async Task EnsureRoleAsync(string roleName)
    {
        if (!await _roles.RoleExistsAsync(roleName))
        {
            var created = await _roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = roleName, NormalizedName = roleName.ToUpperInvariant() });
            if (!created.Succeeded && !await _roles.RoleExistsAsync(roleName))
            {
                throw new InvalidOperationException($"Could not create role '{roleName}': {string.Join("; ", created.Errors.Select(error => error.Description))}");
            }
        }
    }
}
