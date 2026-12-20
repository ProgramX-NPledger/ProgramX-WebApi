using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProgramX.Domain.Scouts;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Platform.Osm;

/// <summary>
/// Owns the OAuth 2.0 authorization-code lifecycle. Tokens never leave the API: they are persisted encrypted,
/// refreshes are serialised per instance and replaced atomically using the credential version.
/// </summary>
public sealed class OsmTokenService : IOsmTokenService
{
    public const string HttpClientName = "osm-token";

    private readonly IServiceScopeFactory _scopes;
    private readonly IHttpClientFactory _httpClients;
    private readonly IOsmSecretProtector _protector;
    private readonly ITimeLimitedDataProtector _stateProtector;
    private readonly OsmOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<OsmTokenService> _logger;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public OsmTokenService(
        IServiceScopeFactory scopes,
        IHttpClientFactory httpClients,
        IOsmSecretProtector protector,
        IDataProtectionProvider dataProtection,
        IOptions<OsmOptions> options,
        TimeProvider time,
        ILogger<OsmTokenService> logger)
    {
        _scopes = scopes;
        _httpClients = httpClients;
        _protector = protector;
        _stateProtector = dataProtection.CreateProtector("ProgramX.Platform.Osm.AuthorizationState.v1").ToTimeLimitedDataProtector();
        _options = options.Value;
        _time = time;
        _logger = logger;
    }

    public OsmAuthorizationStart BeginAuthorization()
    {
        EnsureConfigured();
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(48));
        var state = _stateProtector.Protect(
            JsonSerializer.Serialize(new AuthorizationState(Guid.NewGuid().ToString("N"), verifier)),
            TimeSpan.FromMinutes(Math.Max(1, _options.AuthorizationStateMinutes)));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

        var query = new Dictionary<string, string>
        {
            ["response_type"] = "code",
            ["client_id"] = _options.ClientId,
            ["redirect_uri"] = _options.RedirectUri,
            ["scope"] = _options.Scopes,
            ["state"] = state,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256"
        };
        var url = _options.AuthorizeUrl + "?" + string.Join('&', query.Select(x => $"{Uri.EscapeDataString(x.Key)}={Uri.EscapeDataString(x.Value)}"));
        return new OsmAuthorizationStart(url);
    }

    public async Task CompleteAuthorizationAsync(string code, string state, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        AuthorizationState? payload;
        try
        {
            payload = JsonSerializer.Deserialize<AuthorizationState>(_stateProtector.Unprotect(state));
        }
        catch (CryptographicException)
        {
            throw new ScoutsValidationException("The authorization state is invalid or has expired.");
        }
        if (payload is null)
        {
            throw new ScoutsValidationException("The authorization state is invalid or has expired.");
        }

        await using var scope = _scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IOsmCredentialStore>();
        var current = await store.GetAsync(cancellationToken);
        var secret = _protector.Unprotect(current?.ClientSecretProtected)
            ?? throw new ScoutsContentException(ScoutsFailureKind.NotConfigured);

        OsmTokenResponse tokens;
        try
        {
            tokens = await RequestTokensAsync("TokenExchange", new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = _options.RedirectUri,
                ["client_id"] = _options.ClientId,
                ["client_secret"] = secret,
                ["code_verifier"] = payload.Verifier
            }, cancellationToken);
        }
        catch (OsmPermanentAuthFailure)
        {
            throw new ScoutsValidationException("OSM rejected the authorization code.");
        }

        var saved = await store.SaveAsync(ToStored(tokens, current), current?.Version, cancellationToken);
        if (saved == OsmCredentialSaveResult.Conflict)
        {
            throw new ScoutsContentException(ScoutsFailureKind.Unavailable);
        }
        OsmLog.Authorisation(_logger, "authorised");
    }

    public async Task SetClientSecretAsync(string clientSecret, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(clientSecret) || clientSecret.StartsWith(OsmOptions.PlaceholderPrefix, StringComparison.Ordinal))
        {
            throw new ScoutsValidationException("A real client secret is required.");
        }

        await using var scope = _scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IOsmCredentialStore>();
        var current = await store.GetAsync(cancellationToken);
        // A new secret invalidates previously issued tokens: the operator must authorise again.
        var next = new OsmStoredCredentials(_protector.Protect(clientSecret), null, null, null, Guid.NewGuid());
        if (await store.SaveAsync(next, current?.Version, cancellationToken) == OsmCredentialSaveResult.Conflict)
        {
            throw new ScoutsContentException(ScoutsFailureKind.Unavailable);
        }
        OsmLog.Authorisation(_logger, "client secret replaced");
    }

    public async Task<OsmAuthorizationStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var current = await scope.ServiceProvider.GetRequiredService<IOsmCredentialStore>().GetAsync(cancellationToken);
        return new OsmAuthorizationStatus(
            _options.IsConfigured,
            !string.IsNullOrEmpty(current?.ClientSecretProtected),
            !string.IsNullOrEmpty(current?.RefreshTokenProtected) || !string.IsNullOrEmpty(current?.AccessTokenProtected),
            current?.AccessTokenExpiresAt);
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var current = await ReadAsync(cancellationToken);
        var token = _protector.Unprotect(current?.AccessTokenProtected);
        if (token is not null && IsFresh(current!))
        {
            return token;
        }
        return await RefreshAsync(token ?? string.Empty, cancellationToken);
    }

    public async Task<string> RefreshAsync(string staleAccessToken, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var current = await ReadAsync(cancellationToken);
                var existing = _protector.Unprotect(current?.AccessTokenProtected);
                if (existing is not null && existing != staleAccessToken && IsFresh(current!))
                {
                    return existing;
                }

                var refreshToken = _protector.Unprotect(current?.RefreshTokenProtected);
                var secret = _protector.Unprotect(current?.ClientSecretProtected);
                if (refreshToken is null || secret is null)
                {
                    throw new ScoutsContentException(ScoutsFailureKind.NotConfigured);
                }

                OsmTokenResponse tokens;
                try
                {
                    tokens = await RequestTokensAsync("TokenRefresh", new Dictionary<string, string>
                    {
                        ["grant_type"] = "refresh_token",
                        ["refresh_token"] = refreshToken,
                        ["client_id"] = _options.ClientId,
                        ["client_secret"] = secret
                    }, cancellationToken);
                }
                catch (OsmPermanentAuthFailure)
                {
                    await ClearTokensAsync(current!, cancellationToken);
                    OsmLog.Authorisation(_logger, "refresh rejected; operator reauthorisation required");
                    throw new ScoutsContentException(ScoutsFailureKind.NotConfigured);
                }

                await using var scope = _scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IOsmCredentialStore>();
                if (await store.SaveAsync(ToStored(tokens, current), current!.Version, cancellationToken) == OsmCredentialSaveResult.Saved)
                {
                    return tokens.AccessToken;
                }
                // Another instance rotated the credentials first; loop to pick up its result.
            }
            throw new ScoutsContentException(ScoutsFailureKind.Unavailable);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task<OsmStoredCredentials?> ReadAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOsmCredentialStore>().GetAsync(cancellationToken);
    }

    private async Task ClearTokensAsync(OsmStoredCredentials current, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IOsmCredentialStore>();
        await store.SaveAsync(current with { AccessTokenProtected = null, RefreshTokenProtected = null, AccessTokenExpiresAt = null, Version = Guid.NewGuid() },
            current.Version, cancellationToken);
    }

    private bool IsFresh(OsmStoredCredentials credentials) =>
        credentials.AccessTokenExpiresAt is { } expires
        && expires - TimeSpan.FromSeconds(_options.TokenRefreshSkewSeconds) > _time.GetUtcNow();

    private OsmStoredCredentials ToStored(OsmTokenResponse tokens, OsmStoredCredentials? previous) => new(
        previous?.ClientSecretProtected,
        _protector.Protect(tokens.AccessToken),
        // Keep the old refresh token when the server does not rotate it.
        tokens.RefreshToken is null ? previous?.RefreshTokenProtected : _protector.Protect(tokens.RefreshToken),
        _time.GetUtcNow().AddSeconds(tokens.ExpiresInSeconds),
        Guid.NewGuid());

    private async Task<OsmTokenResponse> RequestTokensAsync(string operation, Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        var client = _httpClients.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, _options.TokenUrl) { Content = new FormUrlEncodedContent(form) };
        request.Options.Set(OsmRequestOptions.Operation, operation);
        request.Options.Set(OsmRequestOptions.CorrelationId, Guid.NewGuid());
        request.Options.Set(OsmRequestOptions.Attempt, 1);

        using var response = await client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new ScoutsContentException(ScoutsFailureKind.RateLimited, OsmApiClient.ParseRetryAfter(response));
        }
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new OsmPermanentAuthFailure();
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new ScoutsContentException(ScoutsFailureKind.Unavailable);
        }

        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var root = document.RootElement;
            var access = root.TryGetProperty("access_token", out var a) && a.ValueKind == JsonValueKind.String ? a.GetString() : null;
            if (string.IsNullOrWhiteSpace(access))
            {
                throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse);
            }
            var refresh = root.TryGetProperty("refresh_token", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() : null;
            var expires = root.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var seconds) && seconds > 0 ? seconds : 3600;
            return new OsmTokenResponse(access, string.IsNullOrWhiteSpace(refresh) ? null : refresh, expires);
        }
        catch (JsonException ex)
        {
            throw new ScoutsContentException(ScoutsFailureKind.InvalidResponse, inner: ex);
        }
    }

    private void EnsureConfigured()
    {
        if (!_options.IsConfigured)
        {
            throw new ScoutsContentException(ScoutsFailureKind.NotConfigured);
        }
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed record AuthorizationState(string Nonce, string Verifier);

    private sealed record OsmTokenResponse(string AccessToken, string? RefreshToken, int ExpiresInSeconds);

    private sealed class OsmPermanentAuthFailure : Exception;
}
