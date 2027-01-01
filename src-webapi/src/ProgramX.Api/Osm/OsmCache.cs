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
            var entries = await db.OsmCacheEntries.AsNoTracking()
                .Where(entry => entry.Generation == generation && hashKeys.Contains(entry.Key))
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

    public bool TryGetCachedJson(ReadSnapshot? snapshot, string key, out string json)
    {
        if (snapshot is not null && snapshot.Entries.TryGetValue(key, out var entry))
        {
            json = entry.Json;
            return true;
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

        if (cached is not null)
            return cached;

        var result = await load(cancellationToken);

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

    public async Task<DateTimeOffset?> GetLatestStoredAtAsync(CancellationToken cancellationToken)
    {
        var generation = await CurrentGenerationAsync(cancellationToken);
        return await db.OsmCacheEntries.AsNoTracking()
            .Where(item => item.Generation == generation)
            .MaxAsync(item => (DateTimeOffset?)item.StoredAt, cancellationToken);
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
