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
            dtos.Add(ToDto(account, await _users.GetRolesAsync(account)));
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
        var dto = new AccountDto(account.Id, account.UserName!, account.Email!, ProgramXConstants.NormalRole, account.Status, false, false);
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
        return Ok(new { account = ToDto(account, await _users.GetRolesAsync(account)) });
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

        return Ok(new { account = ToDto(account, await _users.GetRolesAsync(account)) });
    }

    [HttpPatch("{id:guid}/scouts-role")]
    public Task<IActionResult> UpdateScoutsRole(Guid id, [FromBody] UpdateScoutsRoleRequest request) =>
        SetOptionalRoleAsync(id, request?.Enabled, ProgramXConstants.ScoutsRole, "Scouts");

    [HttpPatch("{id:guid}/scouting-role")]
    public Task<IActionResult> UpdateScoutingRole(Guid id, [FromBody] UpdateScoutingRoleRequest request) =>
        SetOptionalRoleAsync(id, request?.Enabled, ProgramXConstants.ScoutingRole, "Scouting");

    private async Task<IActionResult> SetOptionalRoleAsync(Guid id, bool? selection, string roleName, string label)
    {
        var account = await _users.FindByIdAsync(id.ToString());
        if (account is null)
        {
            return ErrorResponseFactory.Create(404, ProgramXConstants.ErrorCodes.NotFound, "The account was not found.");
        }
        if (selection is not { } enabled)
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, $"{label} role selection is required.");
        }

        if (enabled != await _users.IsInRoleAsync(account, roleName))
        {
            if (enabled)
            {
                await EnsureRoleAsync(roleName);
            }
            var result = enabled
                ? await _users.AddToRoleAsync(account, roleName)
                : await _users.RemoveFromRoleAsync(account, roleName);
            if (!result.Succeeded)
            {
                return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, $"The {label} role could not be updated.");
            }
        }
        return Ok(new { account = ToDto(account, await _users.GetRolesAsync(account)) });
    }

    private static AccountDto ToDto(Account account, IList<string> roles) => new(
        account.Id,
        account.UserName ?? string.Empty,
        account.Email ?? string.Empty,
        roles.Contains(ProgramXConstants.AdminRole) ? ProgramXConstants.AdminRole : ProgramXConstants.NormalRole,
        account.Status,
        roles.Contains(ProgramXConstants.ScoutsRole),
        roles.Contains(ProgramXConstants.ScoutingRole));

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
