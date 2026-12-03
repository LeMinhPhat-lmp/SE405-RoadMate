using Microsoft.Extensions.Caching.Memory;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Maps;

public static class MapCacheExtensions
{
  /// <summary>Cache kết quả THÀNH CÔNG của Goong (tiết kiệm hạn mức); lỗi không bao giờ được cache.</summary>
  public static async Task<Result<T>> GetOrAddAsync<T>(this IMemoryCache memoryCache, string cacheKey, TimeSpan timeToLive, Func<Task<Result<T>>> valueFactory)
  {
    if (timeToLive > TimeSpan.Zero && memoryCache.TryGetValue(cacheKey, out T? cachedValue) && cachedValue is not null) return cachedValue;
    var factoryResult = await valueFactory();
    if (factoryResult.IsSuccess && timeToLive > TimeSpan.Zero) memoryCache.Set(cacheKey, factoryResult.Value, timeToLive);
    return factoryResult;
  }
}
