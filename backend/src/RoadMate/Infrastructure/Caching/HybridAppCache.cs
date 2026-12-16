using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Caching;

namespace RoadMate.Infrastructure.Caching;

/// <summary>
/// Two-tier composite cache (L1 in-memory + L2 Redis).
/// Reads check L1 first, fall back to L2 on miss, and backfill L1 with the shorter of remaining L2 TTL and
/// <see cref="CacheOptions.HybridLocalMaxTtlSeconds"/> so local entries never outlive the shared Redis copy.
/// </summary>
public sealed class HybridAppCache(
  MemoryAppCache localCache,
  RedisAppCache distributedCache,
  IOptions<CacheOptions> cacheOptions) : IAppCache
{
  private static readonly TimeSpan DefaultBackfillFallbackTtl = TimeSpan.FromSeconds(60);

  public async ValueTask<CacheLookup<T>> TryGetAsync<T>(string key, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key)) return CacheLookup<T>.Miss;

    var localLookup = await localCache.TryGetAsync<T>(key, cancellationToken);
    if (localLookup.Found) return localLookup;

    var (distributedLookup, remainingTtl) = await distributedCache.TryGetWithExpiryAsync<T>(key, cancellationToken);
    if (!distributedLookup.Found || distributedLookup.Value is null) return CacheLookup<T>.Miss;

    var backfillTtl = ComputeLocalTtl(remainingTtl ?? DefaultBackfillFallbackTtl);
    if (backfillTtl > TimeSpan.Zero)
    {
      await localCache.SetAsync(key, distributedLookup.Value, backfillTtl, cancellationToken);
    }

    return distributedLookup;
  }

  public async ValueTask SetAsync<T>(string key, T value, TimeSpan timeToLive, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key) || value is null || timeToLive <= TimeSpan.Zero) return;

    await distributedCache.SetAsync(key, value, timeToLive, cancellationToken);
    var localTtl = ComputeLocalTtl(timeToLive);
    if (localTtl > TimeSpan.Zero)
    {
      await localCache.SetAsync(key, value, localTtl, cancellationToken);
    }
  }

  public async ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key)) return;

    await localCache.RemoveAsync(key, cancellationToken);
    await distributedCache.RemoveAsync(key, cancellationToken);
  }

  private TimeSpan ComputeLocalTtl(TimeSpan requestedTtl)
  {
    if (requestedTtl <= TimeSpan.Zero) return TimeSpan.Zero;
    var maxLocalSeconds = cacheOptions.Value.HybridLocalMaxTtlSeconds;
    if (maxLocalSeconds <= 0) return requestedTtl;
    var cap = TimeSpan.FromSeconds(maxLocalSeconds);
    return requestedTtl <= cap ? requestedTtl : cap;
  }
}
