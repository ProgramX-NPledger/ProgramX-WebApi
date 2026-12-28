using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProgramX.Contract;
using ProgramX.Domain;
using ProgramX.Model;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/home")]
[Authorize]
public sealed class HomeController : ControllerBase
{
    private readonly IServiceCatalogRepository _services;
    private readonly UserManager<Account> _users;

    public HomeController(IServiceCatalogRepository services, UserManager<Account> users)
    {
        _services = services;
        _users = users;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(idValue, out var id))
        {
            return ErrorResponseFactory.Create(401, ProgramXConstants.ErrorCodes.Unauthorized, "A valid authenticated identity is required.");
        }

        var account = await _users.Users.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (account is null)
        {
            return ErrorResponseFactory.Create(401, ProgramXConstants.ErrorCodes.Unauthorized, "The account could not be found.");
        }

        var roles = await _users.GetRolesAsync(account);
        var role = roles.Contains(ProgramXConstants.AdminRole) ? ProgramXConstants.AdminRole : ProgramXConstants.NormalRole;
        var catalog = await _services.GetAllAsync(cancellationToken);
        var authorized = catalog.Where(service =>
            service.Audience.Equals("All", StringComparison.OrdinalIgnoreCase)
            || (role == ProgramXConstants.NormalRole && service.Audience.Equals("Normal", StringComparison.OrdinalIgnoreCase))
            || (role == ProgramXConstants.AdminRole && (service.Audience.Equals("Normal", StringComparison.OrdinalIgnoreCase)
                || service.Audience.Equals("Administrators", StringComparison.OrdinalIgnoreCase)
                || service.Audience.Equals("All", StringComparison.OrdinalIgnoreCase))));

        var dtos = authorized.Select(x => new ServiceDto(
            x.Id, x.Name, x.FriendlyName, x.IconUrl, x.PrimaryThemeColor,
            x.DisplayOrder, x.Audience, x.Status)).ToArray();

        return Ok(new HomeResponse(account.UserName ?? string.Empty, account.Email ?? string.Empty, role, dtos, roles.Contains(ProgramXConstants.ScoutsRole), roles.ToArray()));
    }
}
