namespace ProgramX.Platform.Osm;

public sealed record OsmAuthorizationStart(string AuthorizationUrl);

public sealed record OsmAuthorizationStatus(bool ClientConfigured, bool ClientSecretStored, bool Authorised, DateTimeOffset? AccessTokenExpiresAt);

public interface IOsmTokenService
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken);

    /// <summary>Refreshes the access token unless another caller already replaced <paramref name="staleAccessToken"/>.</summary>
    Task<string> RefreshAsync(string staleAccessToken, CancellationToken cancellationToken);

    OsmAuthorizationStart BeginAuthorization();

    Task CompleteAuthorizationAsync(string code, string state, CancellationToken cancellationToken);

    Task SetClientSecretAsync(string clientSecret, CancellationToken cancellationToken);

    Task<OsmAuthorizationStatus> GetStatusAsync(CancellationToken cancellationToken);
}
