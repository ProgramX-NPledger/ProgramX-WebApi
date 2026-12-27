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
    private int readScopeDepth;
    private Guid? readScopeGeneration;

    public sealed class ReadSnapshot
    {
        internal ReadSnapshot(Guid generation, IReadOnlySet<string> keys, IReadOnlyDictionary<string, OsmCacheEntry> entries)
        {
            Generation = generation;
            Keys = keys;
            Entries = entries;
        }

        internal Guid Generation { get; }
        internal IReadOnlySet<string> Keys { get; }
        internal IReadOnlyDictionary<string, OsmCacheEntry> Entries { get; }
    }

    /// <summary>Reuses the generation for sequential cache reads within one request.</summary>
    public IDisposable BeginReadScope()
    {
        readScopeDepth++;
        return new CacheReadScope(this);
    }

    public async Task<ReadSnapshot?> GetReadSnapshotAsync(
        IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        var hashes = keys.Distinct().ToDictionary(key => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key))), key => key);
        if (hashes.Count == 0)
            return null;
        try
        {
            var generation = await ReadGenerationAsync(cancellationToken);
            var hashKeys = hashes.Keys.ToArray();
            var now = clock.GetUtcNow();
            var entries = await db.OsmCacheEntries.AsNoTracking()
                .Where(entry => entry.Generation == generation && hashKeys.Contains(entry.Key)
                    && entry.StoredAt <= now && entry.StoredAt > now - MaximumAge)
                .ToArrayAsync(cancellationToken);
            return new ReadSnapshot(generation, hashes.Values.ToHashSet(),
                entries.ToDictionary(entry => hashes[entry.Key]));
        }
        catch (Exception exception) when (IsCacheFailure(exception))
        {
            logger.LogWarning("OSM cache batch read failed; falling back to individual cache reads.");
            return null;
        }
    }

    public bool TryGetFreshJson(ReadSnapshot? snapshot, string key, out string json)
    {
        if (snapshot is not null && snapshot.Entries.TryGetValue(key, out var entry))
        {
            var age = clock.GetUtcNow() - entry.StoredAt;
            if (age >= TimeSpan.Zero && age < Freshness)
            {
                json = entry.Json;
                return true;
            }
        }
        json = string.Empty;
        return false;
    }

    public async Task<T> GetOrLoadAsync<T>(string key, Func<CancellationToken, Task<T>> load,
        Func<T, bool> cacheable, CancellationToken cancellationToken, ReadSnapshot? snapshot = null)
    {
        var cacheKey = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        Guid? generation = null;
        OsmCacheEntry? entry = null;
        T? cached = default;
        try
        {
            if (snapshot is not null && snapshot.Keys.Contains(key))
            {
                generation = snapshot.Generation;
                snapshot.Entries.TryGetValue(key, out entry);
            }
            else
            {
                generation = await ReadGenerationAsync(cancellationToken);
                entry = await db.OsmCacheEntries.AsNoTracking().SingleOrDefaultAsync(
                    item => item.Key == cacheKey && item.Generation == generation, cancellationToken);
            }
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
            readScopeGeneration = null;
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
        readScopeGeneration = null;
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

    private async Task<Guid> ReadGenerationAsync(CancellationToken cancellationToken)
    {
        if (readScopeDepth > 0 && readScopeGeneration is { } generation)
            return generation;
        var current = await CurrentGenerationAsync(cancellationToken);
        if (readScopeDepth > 0)
            readScopeGeneration = current;
        return current;
    }

    private static bool IsCacheFailure(Exception exception) =>
        exception is DbException or DbUpdateException or TimeoutException or RetryLimitExceededException or OsmCacheUnavailableException;

    private sealed class OsmCacheUnavailableException : Exception;

    private sealed class CacheReadScope(OsmCache cache) : IDisposable
    {
        private bool disposed;

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (--cache.readScopeDepth == 0)
                cache.readScopeGeneration = null;
        }
    }
}
