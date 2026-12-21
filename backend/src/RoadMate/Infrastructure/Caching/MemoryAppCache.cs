using Microsoft.Extensions.Caching.Memory;
using RoadMate.Application.Abstractions.Caching;

namespace RoadMate.Infrastructure.Caching;

/// <summary>L1 in-memory cache adapter backed by <see cref="IMemoryCache"/> with bounded entry sizing.</summary>
public sealed class MemoryAppCache(IMemoryCache memoryCache) : IAppCache
{
  public ValueTask<CacheLookup<T>> TryGetAsync<T>(string key, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key)) return ValueTask.FromResult(CacheLookup<T>.Miss);
    return memoryCache.TryGetValue(key, out T? cachedValue) && cachedValue is not null
      ? ValueTask.FromResult(CacheLookup<T>.Hit(cachedValue))
      : ValueTask.FromResult(CacheLookup<T>.Miss);
  }

  public ValueTask SetAsync<T>(string key, T value, TimeSpan timeToLive, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key) || value is null || timeToLive <= TimeSpan.Zero) return ValueTask.CompletedTask;

    memoryCache.Set(key, value, new MemoryCacheEntryOptions
    {
      AbsoluteExpirationRelativeToNow = timeToLive,
      Size = 1
    });
    return ValueTask.CompletedTask;
  }

  public ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default)
  {
    if (!string.IsNullOrEmpty(key)) memoryCache.Remove(key);
    return ValueTask.CompletedTask;
  }
}
