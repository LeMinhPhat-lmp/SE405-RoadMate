using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Maps;

public static class MapCacheExtensions
{
  private static readonly ConditionalWeakTable<IAppCache, ConcurrentDictionary<string, object>> InFlightByCache = new();

  /// <summary>
  /// Cache kết quả THÀNH CÔNG của Goong/Open-Meteo (tiết kiệm hạn mức) kèm single-flight coalescing
  /// để tránh cache stampede; lỗi không bao giờ được cache.
  /// </summary>
  public static async Task<Result<T>> GetOrAddAsync<T>(
    this IAppCache cache,
    string cacheKey,
    TimeSpan timeToLive,
    Func<Task<Result<T>>> valueFactory,
    CancellationToken cancellationToken = default,
    Func<T, bool>? shouldCache = null)
  {
    if (timeToLive <= TimeSpan.Zero) return await valueFactory();

    var lookup = await cache.TryGetAsync<T>(cacheKey, cancellationToken);
    if (lookup.Found && lookup.Value is not null) return lookup.Value;

    var inFlightMap = InFlightByCache.GetOrCreateValue(cache);
    var inflightKey = $"{typeof(T).FullName}:{cacheKey}";
    Lazy<Task<Result<T>>>? createdLazy = null;
    createdLazy = new Lazy<Task<Result<T>>>(async () =>
    {
      try
      {
        var existing = await cache.TryGetAsync<T>(cacheKey, CancellationToken.None);
        if (existing.Found && existing.Value is not null) return existing.Value;

        var factoryResult = await valueFactory();
        if (factoryResult.IsSuccess && (shouldCache?.Invoke(factoryResult.Value) ?? true))
        {
          await cache.SetAsync(cacheKey, factoryResult.Value, timeToLive, CancellationToken.None);
        }
        return factoryResult;
      }
      finally
      {
        inFlightMap.TryRemove(new KeyValuePair<string, object>(inflightKey, createdLazy!));
      }
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    var activeLazy = (Lazy<Task<Result<T>>>)inFlightMap.GetOrAdd(inflightKey, createdLazy);
    return await activeLazy.Value;
  }
}
