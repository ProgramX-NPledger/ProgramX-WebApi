using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using ProgramX.Contract;
using ProgramX.Model;

namespace ProgramX.Api.ScoutScores;

public sealed class ScoutingRoleRequirement : IAuthorizationRequirement
{
}

public sealed class ScoutingRoleAuthorizationHandler(UserManager<Account> users)
    : AuthorizationHandler<ScoutingRoleRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ScoutingRoleRequirement requirement)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var accountId))
            return;

        var account = await users.FindByIdAsync(accountId.ToString());
        if (account is not null && await users.IsInRoleAsync(account, ProgramXConstants.ScoutingRole))
            context.Succeed(requirement);
    }
}
