using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Maps;

public static class MapCacheExtensions
{
  private static readonly ConcurrentDictionary<string, object> InFlight = new(StringComparer.Ordinal);

  /// <summary>
  /// Cache kết quả THÀNH CÔNG của Goong/Open-Meteo (tiết kiệm hạn mức) kèm single-flight coalescing
  /// để tránh cache stampede; lỗi không bao giờ được cache.
  /// </summary>
  public static async Task<Result<T>> GetOrAddAsync<T>(this IMemoryCache memoryCache, string cacheKey, TimeSpan timeToLive, Func<Task<Result<T>>> valueFactory)
  {
    if (timeToLive <= TimeSpan.Zero) return await valueFactory();
    if (memoryCache.TryGetValue(cacheKey, out T? cachedValue) && cachedValue is not null) return cachedValue;

    var inflightKey = $"{typeof(T).FullName}:{cacheKey}";
    Lazy<Task<Result<T>>>? createdLazy = null;
    createdLazy = new Lazy<Task<Result<T>>>(async () =>
    {
      try
      {
        if (memoryCache.TryGetValue(cacheKey, out T? existing) && existing is not null) return existing;
        var factoryResult = await valueFactory();
        if (factoryResult.IsSuccess)
        {
          memoryCache.Set(cacheKey, factoryResult.Value, new MemoryCacheEntryOptions
          {
            AbsoluteExpirationRelativeToNow = timeToLive,
            Size = 1
          });
        }
        return factoryResult;
      }
      finally
      {
        InFlight.TryRemove(new KeyValuePair<string, object>(inflightKey, createdLazy!));
      }
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    var activeLazy = (Lazy<Task<Result<T>>>)InFlight.GetOrAdd(inflightKey, createdLazy);
    return await activeLazy.Value;
  }
}
