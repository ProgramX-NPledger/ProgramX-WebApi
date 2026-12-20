using Microsoft.EntityFrameworkCore;
using ProgramX.Model;
using ProgramX.Platform.Osm.Model;

namespace ProgramX.Data;

public sealed class OsmCredentialStore : IOsmCredentialStore
{
    private readonly ProgramXDbContext _db;

    public OsmCredentialStore(ProgramXDbContext db)
    {
        _db = db;
    }

    public async Task<OsmStoredCredentials?> GetAsync(CancellationToken cancellationToken)
    {
        var row = await _db.OsmCredentials.AsNoTracking().SingleOrDefaultAsync(x => x.Id == OsmCredential.SingletonId, cancellationToken);
        return row is null ? null : new OsmStoredCredentials(
            row.ClientSecretProtected, row.AccessTokenProtected, row.RefreshTokenProtected, row.AccessTokenExpiresAt, row.Version);
    }

    public async Task<OsmCredentialSaveResult> SaveAsync(OsmStoredCredentials credentials, Guid? expectedVersion, CancellationToken cancellationToken)
    {
        var row = await _db.OsmCredentials.SingleOrDefaultAsync(x => x.Id == OsmCredential.SingletonId, cancellationToken);
        if (row is null)
        {
            if (expectedVersion is not null)
            {
                return OsmCredentialSaveResult.Conflict;
            }
            row = new OsmCredential();
            _db.OsmCredentials.Add(row);
        }
        else if (expectedVersion != row.Version)
        {
            return OsmCredentialSaveResult.Conflict;
        }

        row.ClientSecretProtected = credentials.ClientSecretProtected;
        row.AccessTokenProtected = credentials.AccessTokenProtected;
        row.RefreshTokenProtected = credentials.RefreshTokenProtected;
        row.AccessTokenExpiresAt = credentials.AccessTokenExpiresAt;
        row.Version = credentials.Version;

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return OsmCredentialSaveResult.Saved;
        }
        catch (DbUpdateException)
        {
            // Covers both a lost optimistic-concurrency race and a concurrent first insert.
            _db.ChangeTracker.Clear();
            return OsmCredentialSaveResult.Conflict;
        }
    }
}
