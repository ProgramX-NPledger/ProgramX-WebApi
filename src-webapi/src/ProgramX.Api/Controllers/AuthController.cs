using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using ProgramX.Contract;
using ProgramX.Model;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly SignInManager<Account> _signIn;
    private readonly UserManager<Account> _users;
    private readonly IConfiguration _configuration;

    public AuthController(SignInManager<Account> signIn, UserManager<Account> users, IConfiguration configuration)
    {
        _signIn = signIn;
        _users = users;
        _configuration = configuration;
    }

    [AllowAnonymous]
    [HttpPost("sign-in")]
    public async Task<IActionResult> SignIn([FromBody] SignInRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "Username and password are required.");
        }

        var account = await _users.FindByNameAsync(request.Username);
        if (account is null)
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "The username or password is invalid.");
        }
        if (account.Status == ProgramXConstants.SuspendedStatus)
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "This account is suspended.");
        }

        var result = await _signIn.CheckPasswordSignInAsync(account, request.Password, lockoutOnFailure: false);
        if (!result.Succeeded)
        {
            return ErrorResponseFactory.Create(422, ProgramXConstants.ErrorCodes.ValidationError, "The username or password is invalid.");
        }

        var roles = await _users.GetRolesAsync(account);
        var role = roles.Contains(ProgramXConstants.AdminRole) ? ProgramXConstants.AdminRole : ProgramXConstants.NormalRole;
        var signingKey = _configuration["Jwt:SigningKey"] ?? throw new InvalidOperationException("Jwt:SigningKey is required.");
        var issuer = _configuration["Jwt:Issuer"];
        var audience = _configuration["Jwt:Audience"];
        var lifetime = int.TryParse(_configuration["Jwt:LifetimeMinutes"], out var parsed) ? parsed : 600;

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new Claim(ClaimTypes.Name, account.UserName ?? string.Empty),
            new Claim(ClaimTypes.Email, account.Email ?? string.Empty)
        };
        claims.AddRange(roles.Select(accountRole => new Claim(ClaimTypes.Role, accountRole)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            expires: DateTime.UtcNow.AddMinutes(lifetime),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        var accessToken = new JwtSecurityTokenHandler().WriteToken(token);
        return Ok(new SignInResponse(accessToken, account.UserName ?? string.Empty, account.Email ?? string.Empty, role, roles.Contains(ProgramXConstants.ScoutsRole), roles.ToArray()));
    }

    [Authorize]
    [HttpPost("sign-out")]
    public async Task<IActionResult> SignOutSession()
    {
        await Task.CompletedTask;
        return NoContent();
    }
}
