using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using ProgramX.Data;

namespace ProgramX.Api.Osm;

public interface IOsmTokenStore
{
    Task<T> ExecuteAsync<T>(Func<OsmTokens?, Task<(OsmTokens? Updated, T Result)>> action, CancellationToken cancellationToken);
}

public sealed class OsmTokenStore(ProgramXDbContext db, IDataProtectionProvider protection, IConfiguration configuration) : IOsmTokenStore
{
    public async Task<T> ExecuteAsync<T>(Func<OsmTokens?, Task<(OsmTokens? Updated, T Result)>> action, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(configuration["Osm:ProtectionCertificate"]) || !db.Database.IsSqlServer())
            throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);

        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        var locked = false;
        try
        {
            await using (var acquire = connection.CreateCommand())
            {
                acquire.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock @Resource = 'ProgramX.Osm.Tokens', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 15000; SELECT @result;";
                var result = Convert.ToInt32(await acquire.ExecuteScalarAsync(cancellationToken));
                if (result < 0)
                    throw new OsmTokenException(StatusCodes.Status503ServiceUnavailable);
                locked = true;
            }
            var protector = protection.CreateProtector("ProgramX.Osm.Tokens.v1");
            OsmTokens? current = null;
            await using (var read = connection.CreateCommand())
            {
                read.CommandText = "SELECT [ProtectedTokens] FROM [OsmCredentials] WHERE [Id] = 1";
                var value = await read.ExecuteScalarAsync(cancellationToken);
                if (value is string encrypted)
                {
                    current = JsonSerializer.Deserialize<OsmTokens>(protector.Unprotect(encrypted))
                        ?? throw new InvalidOperationException("The stored OSM authorization is invalid.");
                }
            }
            var (updated, resultValue) = await action(current);
            if (updated is not null)
            {
                var ciphertext = protector.Protect(JsonSerializer.Serialize(updated));
                await using var write = connection.CreateCommand();
                write.CommandText = "UPDATE [OsmCredentials] SET [ProtectedTokens] = @tokens WHERE [Id] = 1; IF @@ROWCOUNT = 0 INSERT INTO [OsmCredentials] ([Id], [ProtectedTokens]) VALUES (1, @tokens);";
                var parameter = write.CreateParameter();
                parameter.ParameterName = "@tokens";
                parameter.DbType = DbType.String;
                parameter.Value = ciphertext;
                write.Parameters.Add(parameter);
                await write.ExecuteNonQueryAsync(cancellationToken);
            }
            return resultValue;
        }
        finally
        {
            try
            {
                if (locked)
                {
                    await using var release = connection.CreateCommand();
                    release.CommandText = "EXEC sp_releaseapplock @Resource = 'ProgramX.Osm.Tokens', @LockOwner = 'Session';";
                    await release.ExecuteNonQueryAsync(CancellationToken.None);
                }
            }
            finally
            {
                await connection.CloseAsync();
            }
        }
    }
}
