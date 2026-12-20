namespace ProgramX.Platform.Osm.Model;

/// <summary>Credential material as persisted: every secret value is already encrypted.</summary>
public sealed record OsmStoredCredentials(
    string? ClientSecretProtected,
    string? AccessTokenProtected,
    string? RefreshTokenProtected,
    DateTimeOffset? AccessTokenExpiresAt,
    Guid Version);

public enum OsmCredentialSaveResult
{
    Saved,
    Conflict
}

public interface IOsmCredentialStore
{
    Task<OsmStoredCredentials?> GetAsync(CancellationToken cancellationToken);

    /// <summary>Atomically replaces the credentials if <paramref name="expectedVersion"/> is still current.</summary>
    Task<OsmCredentialSaveResult> SaveAsync(OsmStoredCredentials credentials, Guid? expectedVersion, CancellationToken cancellationToken);
}
