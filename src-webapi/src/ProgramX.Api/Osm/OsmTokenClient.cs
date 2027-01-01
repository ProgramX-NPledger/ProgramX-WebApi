using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProgramX.Api.Osm;

public interface IOsmTokenClient
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken);
}

public sealed class OsmTokenException(
    int statusCode,
    string? retryAfter = null,
    bool transient = false,
    string? failureReason = null) : Exception("OSM authorization is unavailable.")
{
    public int StatusCode { get; } = statusCode;
    public string? RetryAfter { get; } = retryAfter;
    public bool Transient { get; } = transient;
    public string? FailureReason { get; } = failureReason;
}

public sealed record OsmTokens(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAt, string? GrantedScopes = null);

public sealed class OsmTokenEndpoint(HttpClient httpClient, IConfiguration configuration, ILogger<OsmTokenEndpoint> logger)
{
    private const string DefaultScopes = "section:event:read section:programme:read section:member:read section:badge:read section:attendance:read";
    private const string TokenEndpoint = "https://www.onlinescoutmanager.co.uk/oauth/token";

    public bool TryGetAuthorizationScopes(out string scopes)
    {
        scopes = configuration["Osm:Scopes"] ?? DefaultScopes;
        if (!ValidScopes(scopes))
        {
            logger.LogWarning("OSM scopes configuration is invalid.");
            return false;
        }
        return true;
    }

    private static bool ValidScopes(string scopes) =>
        scopes.Split(' ').All(token => token.Length > 0 &&
            token.All(c => c >= '!' && c <= '~' && c is not ('"' or '\\')));

    public async Task<OsmTokens> ExchangeAsync(string grant, string value, CancellationToken cancellationToken)
    {
        var clientId = configuration["Osm:ClientId"];
        var clientSecret = configuration["Osm:ClientSecret"];
        var redirectUri = configuration["Osm:RedirectUri"];
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret) ||
            string.IsNullOrWhiteSpace(redirectUri))
        {
            logger.LogWarning("OSM authorization is not configured.");
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        }

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = grant,
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret
        };
        if (grant == "authorization_code")
        {
            form["code"] = value;
            form["redirect_uri"] = redirectUri;
        }
        else if (grant == "refresh_token")
        {
            form["refresh_token"] = value;
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(grant));
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint) { Content = new FormUrlEncodedContent(form) };
        var correlationId = Guid.NewGuid();
        var stopwatch = Stopwatch.StartNew();
        int? status = null;
        string? retryAfter = null;
        var outcome = "failure";
        logger.LogInformation("OSM request started: {CorrelationId} {Operation} {Method} {Attempt}", correlationId, "token", "POST", 1);
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                retryAfter = response.StatusCode == HttpStatusCode.TooManyRequests ? response.Headers.RetryAfter?.ToString() : null;
                throw new OsmTokenException(response.StatusCode == HttpStatusCode.TooManyRequests
                    ? StatusCodes.Status429TooManyRequests : StatusCodes.Status502BadGateway, retryAfter,
                    response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500);
            }
            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken);
            if (string.IsNullOrWhiteSpace(token?.AccessToken) ||
                !string.Equals(token.TokenType, "Bearer", StringComparison.OrdinalIgnoreCase) ||
                token.ExpiresIn is null or <= 0 or > 31536000 ||
                (token.Scope is not null && !ValidScopes(token.Scope)))
            {
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            }
            outcome = "success";
            return new OsmTokens(token.AccessToken, token.RefreshToken, DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn.Value), token.Scope);
        }
        catch (JsonException)
        {
            outcome = "invalid_response";
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        }
        catch (HttpRequestException)
        {
            outcome = "transport_error";
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable, transient: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            outcome = "timeout";
            throw new OsmTokenException(StatusCodes.Status504GatewayTimeout, transient: true);
        }
        catch (OperationCanceledException)
        {
            outcome = "cancelled";
            throw;
        }
        finally
        {
            logger.LogInformation("OSM request completed: {CorrelationId} {Operation} {Method} {Attempt} {StatusCode} {Outcome} {RetryAfter} {DurationMs}",
                correlationId, "token", "POST", 1, status, outcome, retryAfter, stopwatch.ElapsedMilliseconds);
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("token_type")] string? TokenType,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("expires_in")] int? ExpiresIn,
        [property: JsonPropertyName("scope")] string? Scope);
}

public sealed class OsmTokenClient(IOsmTokenStore store, OsmTokenEndpoint endpoint) : IOsmTokenClient
{
    public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken) =>
        store.ExecuteAsync(async existing =>
        {
            if (existing is null)
                throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
            if (existing.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
                return (null, existing.AccessToken);
            if (string.IsNullOrWhiteSpace(existing.RefreshToken))
                throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
            var updated = await endpoint.ExchangeAsync("refresh_token", existing.RefreshToken, cancellationToken);
            updated = updated with
            {
                RefreshToken = updated.RefreshToken ?? existing.RefreshToken,
                GrantedScopes = updated.GrantedScopes ?? existing.GrantedScopes
            };
            return (updated, updated.AccessToken);
        }, cancellationToken);
}
