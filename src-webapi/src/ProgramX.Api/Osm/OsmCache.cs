using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ProgramX.Data;
using ProgramX.Model;

namespace ProgramX.Api.Osm;

public sealed class OsmCache(ProgramXDbContext db, TimeProvider clock, ILogger<OsmCache> logger)
{
    private static readonly TimeSpan Freshness = TimeSpan.FromHours(1);
    private static readonly TimeSpan MaximumAge = TimeSpan.FromDays(7);

    public async Task<IReadOnlyDictionary<string, string>> GetFreshEntriesAsync(
        IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        var hashes = keys.Distinct().ToDictionary(key => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key))), key => key);
        if (hashes.Count == 0)
            return new Dictionary<string, string>();
        try
        {
            var generation = await CurrentGenerationAsync(cancellationToken);
            var now = clock.GetUtcNow();
            var hashKeys = hashes.Keys.ToArray();
            var entries = await db.OsmCacheEntries.AsNoTracking()
                .Where(entry => entry.Generation == generation && hashKeys.Contains(entry.Key)
                    && entry.StoredAt <= now && entry.StoredAt > now - Freshness)
                .ToArrayAsync(cancellationToken);
            return entries.ToDictionary(entry => hashes[entry.Key], entry => entry.Json);
        }
        catch (Exception exception) when (IsCacheFailure(exception))
        {
            logger.LogWarning("OSM cache batch read failed; requesting live data.");
            return new Dictionary<string, string>();
        }
    }

    public async Task<T> GetOrLoadAsync<T>(string key, Func<CancellationToken, Task<T>> load,
        Func<T, bool> cacheable, CancellationToken cancellationToken)
    {
        var cacheKey = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        Guid? generation = null;
        OsmCacheEntry? entry = null;
        T? cached = default;
        try
        {
            generation = await CurrentGenerationAsync(cancellationToken);
            entry = await db.OsmCacheEntries.AsNoTracking().SingleOrDefaultAsync(
                item => item.Key == cacheKey && item.Generation == generation, cancellationToken);
            if (entry is not null)
            {
                try
                {
                    cached = JsonSerializer.Deserialize<T>(entry.Json);
                    if (cached is null)
                        logger.LogWarning("An OSM cache entry contained no data.");
                }
                catch (JsonException)
                {
                    logger.LogWarning("An OSM cache entry contained invalid data.");
                }
            }
        }
        catch (Exception exception) when (IsCacheFailure(exception))
        {
            logger.LogWarning("OSM cache read failed; requesting live data.");
        }

        var age = entry is null ? TimeSpan.MaxValue : clock.GetUtcNow() - entry.StoredAt;
        if (cached is not null && age >= TimeSpan.Zero && age < Freshness)
            return cached;

        T result;
        try
        {
            result = await load(cancellationToken);
        }
        catch (OsmTokenException exception) when (exception.Transient && cached is not null && age >= TimeSpan.Zero && age < MaximumAge)
        {
            var stillCurrent = false;
            try
            {
                stillCurrent = await CurrentGenerationAsync(cancellationToken) == generation;
            }
            catch (Exception cacheException) when (IsCacheFailure(cacheException))
            {
                logger.LogWarning("OSM cache generation could not be verified; expired data will not be used.");
            }
            if (!stillCurrent)
                throw;
            logger.LogWarning("OSM is temporarily unavailable; serving previously cached public data.");
            return cached;
        }

        if (generation.HasValue && result is not null && cacheable(result))
        {
            try
            {
                var existing = await db.OsmCacheEntries.SingleOrDefaultAsync(item => item.Key == cacheKey, cancellationToken);
                if (existing is null)
                {
                    existing = new OsmCacheEntry
                    {
                        Key = cacheKey, Generation = generation.Value, StoredAt = clock.GetUtcNow(),
                        Json = JsonSerializer.Serialize(result)
                    };
                    db.OsmCacheEntries.Add(existing);
                }
                else if (existing.Generation == generation)
                {
                    existing.StoredAt = clock.GetUtcNow();
                    existing.Json = JsonSerializer.Serialize(result);
                }
                await db.SaveChangesAsync(cancellationToken);
                db.Entry(existing).State = EntityState.Detached;
            }
            catch (Exception exception) when (IsCacheFailure(exception))
            {
                db.ChangeTracker.Clear();
                logger.LogWarning("OSM cache write failed; returning live data.");
            }
        }
        return result;
    }

    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        if (!db.Database.IsRelational())
        {
            db.OsmCacheEntries.RemoveRange(await db.OsmCacheEntries.ToListAsync(cancellationToken));
            var current = await db.OsmCacheGenerations.SingleAsync(cancellationToken);
            db.OsmCacheGenerations.Remove(current);
            await db.SaveChangesAsync(cancellationToken);
            db.OsmCacheGenerations.Add(new OsmCacheGeneration { Id = 1, Token = Guid.NewGuid() });
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var current = await db.OsmCacheGenerations.SingleAsync(cancellationToken);
            db.OsmCacheGenerations.Remove(current);
            await db.SaveChangesAsync(cancellationToken);
            db.OsmCacheGenerations.Add(new OsmCacheGeneration { Id = 1, Token = Guid.NewGuid() });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    public async Task DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var cutoff = clock.GetUtcNow() - MaximumAge;
        if (db.Database.IsRelational())
            await db.OsmCacheEntries.Where(entry => entry.StoredAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        else
        {
            db.OsmCacheEntries.RemoveRange(await db.OsmCacheEntries.Where(entry => entry.StoredAt < cutoff).ToListAsync(cancellationToken));
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<Guid> CurrentGenerationAsync(CancellationToken cancellationToken)
    {
        var generation = await db.OsmCacheGenerations.AsNoTracking().Select(item => (Guid?)item.Token)
            .SingleOrDefaultAsync(cancellationToken);
        return generation ?? throw new OsmCacheUnavailableException();
    }

    private static bool IsCacheFailure(Exception exception) =>
        exception is DbException or DbUpdateException or TimeoutException or RetryLimitExceededException or OsmCacheUnavailableException;

    private sealed class OsmCacheUnavailableException : Exception;
}
