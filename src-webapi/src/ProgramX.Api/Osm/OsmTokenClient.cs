using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProgramX.Api.Osm;

public interface IOsmTokenClient
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken);
}

public sealed class OsmTokenException(int statusCode, string? retryAfter = null) : Exception("OSM token acquisition failed.")
{
    public int StatusCode { get; } = statusCode;
    public string? RetryAfter { get; } = retryAfter;
}

public sealed class OsmTokenClient(HttpClient httpClient, IConfiguration configuration, ILogger<OsmTokenClient> logger) : IOsmTokenClient
{
    private const string TokenEndpoint = "https://www.onlinescoutmanager.co.uk/oauth/token";
    private const string Scopes = "section:event:read section:programme:read";

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        var clientId = configuration["Osm:ClientId"];
        var clientSecret = configuration["Osm:ClientSecret"];
        var authentication = configuration["Osm:ClientAuthentication"] ?? "basic";
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret) ||
            (authentication != "basic" && authentication != "form"))
        {
            logger.LogWarning("OSM token acquisition is not configured correctly.");
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint);
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["scope"] = Scopes
        };
        if (authentication == "basic")
        {
            var credentials = $"{WebUtility.UrlEncode(clientId)}:{WebUtility.UrlEncode(clientSecret)}";
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials)));
        }
        else
        {
            form["client_id"] = clientId;
            form["client_secret"] = clientSecret;
        }
        request.Content = new FormUrlEncodedContent(form);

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
                retryAfter = response.StatusCode == HttpStatusCode.TooManyRequests
                    ? response.Headers.RetryAfter?.ToString()
                    : null;
                throw new OsmTokenException(response.StatusCode == HttpStatusCode.TooManyRequests
                    ? StatusCodes.Status429TooManyRequests
                    : StatusCodes.Status502BadGateway, retryAfter);
            }

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken);
            if (string.IsNullOrWhiteSpace(token?.AccessToken) ||
                !string.Equals(token.TokenType, "Bearer", StringComparison.OrdinalIgnoreCase))
            {
                throw new OsmTokenException(StatusCodes.Status502BadGateway);
            }

            outcome = "success";
            return token.AccessToken;
        }
        catch (JsonException)
        {
            outcome = "invalid_response";
            throw new OsmTokenException(StatusCodes.Status502BadGateway);
        }
        catch (HttpRequestException)
        {
            outcome = "transport_error";
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            outcome = "timeout";
            throw new OsmTokenException(StatusCodes.Status504GatewayTimeout);
        }
        catch (OperationCanceledException)
        {
            outcome = "cancelled";
            throw;
        }
        finally
        {
            logger.LogInformation(
                "OSM request completed: {CorrelationId} {Operation} {Method} {Attempt} {StatusCode} {Outcome} {RetryAfter} {DurationMs}",
                correlationId, "token", "POST", 1, status, outcome, retryAfter, stopwatch.ElapsedMilliseconds);
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("token_type")] string? TokenType);
}
