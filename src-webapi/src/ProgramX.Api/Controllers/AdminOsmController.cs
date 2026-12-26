using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using ProgramX.Api.Osm;
using ProgramX.Contract;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Controllers;

[ApiController]
[Route("api/admin/osm")]
public sealed class AdminOsmController(
    ProgramXDbContext db, UserManager<Account> users, IConfiguration configuration,
    OsmTokenEndpoint endpoint, IOsmTokenStore tokenStore, IOsmTokenClient tokenClient, OsmCache cache,
    ILogger<AdminOsmController> logger) : ControllerBase
{
    private const string CookieName = "__Secure-ProgramXOsm";

    [Authorize(Roles = ProgramXConstants.AdminRole)]
    [HttpPost("authorize")]
    public async Task<IActionResult> AuthorizeOsm(CancellationToken cancellationToken)
    {
        NoStore();
        if (!TryConfiguration(out var redirectUri, out _, out _) ||
            !Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var accountId))
            return Unavailable();

        var state = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        await db.OsmAuthorizationStates.Where(x => x.ExpiresAt < DateTimeOffset.UtcNow).ExecuteDeleteAsync(cancellationToken);
        db.OsmAuthorizationStates.Add(new OsmAuthorizationState
        {
            StateHash = Hash(state),
            AccountId = accountId,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10)
        });
        await db.SaveChangesAsync(cancellationToken);
        var launch = QueryHelpers.AddQueryString(new Uri(redirectUri, "/api/admin/osm/launch").ToString(), "state", state);
        return Ok(new { url = launch });
    }

    [AllowAnonymous]
    [HttpGet("launch")]
    public async Task<IActionResult> Launch([FromQuery] string? state, CancellationToken cancellationToken)
    {
        NoStore();
        if (!TryConfiguration(out _, out var clientId, out var scopes) || !ValidState(state))
            return BadRequest();
        var pending = await db.OsmAuthorizationStates.AsNoTracking().SingleOrDefaultAsync(
            x => x.StateHash == Hash(state!) && x.ExpiresAt > DateTimeOffset.UtcNow, cancellationToken);
        if (pending is null)
            return BadRequest();

        Response.Cookies.Append(CookieName, state!, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/api/admin/osm/callback",
            MaxAge = TimeSpan.FromMinutes(10),
            IsEssential = true
        });
        var url = QueryHelpers.AddQueryString("https://www.onlinescoutmanager.co.uk/oauth/authorize",
            new Dictionary<string, string?>
            {
                ["response_type"] = "code",
                ["client_id"] = clientId,
                ["redirect_uri"] = configuration["Osm:RedirectUri"],
                ["scope"] = scopes,
                ["state"] = state
            });
        return Redirect(url);
    }

    [AllowAnonymous]
    [HttpGet("callback")]
    public async Task<IActionResult> Callback([FromQuery] string? state, [FromQuery] string? code, CancellationToken cancellationToken)
    {
        NoStore();
        var cookie = Request.Cookies[CookieName];
        Response.Cookies.Delete(CookieName, new CookieOptions { Secure = true, HttpOnly = true, SameSite = SameSiteMode.Lax, Path = "/api/admin/osm/callback" });
        if (!ValidState(state) || !ValidState(cookie) ||
            !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(state!), Encoding.ASCII.GetBytes(cookie!)))
            return BadRequest();

        var hash = Hash(state!);
        var pending = await db.OsmAuthorizationStates.AsNoTracking().SingleOrDefaultAsync(x => x.StateHash == hash, cancellationToken);
        if (pending is null || pending.ExpiresAt <= DateTimeOffset.UtcNow)
            return BadRequest();
        db.OsmAuthorizationStates.Remove(pending);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return BadRequest();
        }
        var admin = await users.FindByIdAsync(pending.AccountId.ToString());
        if (admin is null || admin.Status != ProgramXConstants.ActiveStatus || !await users.IsInRoleAsync(admin, ProgramXConstants.AdminRole))
            return BadRequest();
        if (string.IsNullOrWhiteSpace(code) || code.Length > 4096)
            return ErrorResponseFactory.Create(400, ProgramXConstants.ErrorCodes.BadRequest, "OSM authorization was not completed.");

        try
        {
            await cache.FlushAsync(cancellationToken);
            await tokenStore.ExecuteAsync(async _ =>
            {
                var tokens = await endpoint.ExchangeAsync("authorization_code", code, cancellationToken);
                return (tokens, true);
            }, cancellationToken);
            await cache.FlushAsync(cancellationToken);
            logger.LogInformation("OSM authorization completed.");
            return Content("OSM authorization completed. You may return to ProgramX.", "text/plain");
        }
        catch (OsmTokenException exception)
        {
            logger.LogWarning("OSM authorization failed with status {StatusCode}.", exception.StatusCode);
            return ErrorResponseFactory.Create(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable, "OSM authorization failed.");
        }
    }

    [Authorize(Roles = ProgramXConstants.AdminRole)]
    [HttpPost("verify")]
    public async Task<IActionResult> Verify(CancellationToken cancellationToken)
    {
        NoStore();
        try
        {
            await tokenClient.GetAccessTokenAsync(cancellationToken);
            return NoContent();
        }
        catch (OsmTokenException exception)
        {
            if (exception.RetryAfter is not null)
                Response.Headers.RetryAfter = exception.RetryAfter;
            return ErrorResponseFactory.Create(exception.StatusCode, ProgramXConstants.ErrorCodes.ServiceUnavailable, "OSM authorization is unavailable.");
        }
    }

    private bool TryConfiguration(out Uri redirectUri, out string clientId, out string scopes)
    {
        clientId = configuration["Osm:ClientId"] ?? string.Empty;
        var validScopes = endpoint.TryGetAuthorizationScopes(out scopes);
        var rawUri = configuration["Osm:RedirectUri"];
        var valid = Uri.TryCreate(rawUri, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || (uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp)) &&
            uri.AbsolutePath == "/api/admin/osm/callback" && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) &&
            !string.IsNullOrWhiteSpace(clientId) && !string.IsNullOrWhiteSpace(configuration["Osm:ClientSecret"]) && validScopes &&
            db.Database.IsSqlServer();
        redirectUri = uri!;
        return valid;
    }

    private static bool ValidState(string? state) =>
        state is { Length: 43 } && state.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static string Hash(string state) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(state)));

    private void NoStore()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
    }

    private ObjectResult Unavailable() =>
        ErrorResponseFactory.Create(503, ProgramXConstants.ErrorCodes.ServiceUnavailable, "OSM authorization is not configured.");
}
