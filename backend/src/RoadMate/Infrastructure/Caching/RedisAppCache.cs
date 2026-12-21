using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Caching;
using StackExchange.Redis;

namespace RoadMate.Infrastructure.Caching;

/// <summary>L2 distributed cache adapter backed by Redis via <see cref="IConnectionMultiplexer"/>.</summary>
public sealed class RedisAppCache(
  IConnectionMultiplexer multiplexer,
  ICacheSerializer serializer,
  IOptions<CacheOptions> cacheOptions,
  ILogger<RedisAppCache> logger) : IAppCache
{
  private const string KeyScope = "cache";

  public async ValueTask<CacheLookup<T>> TryGetAsync<T>(string key, CancellationToken cancellationToken = default)
  {
    var (lookup, _) = await TryGetWithExpiryAsync<T>(key, cancellationToken);
    return lookup;
  }

  internal async ValueTask<(CacheLookup<T> Lookup, TimeSpan? RemainingTtl)> TryGetWithExpiryAsync<T>(string key, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key)) return (CacheLookup<T>.Miss, null);
    cancellationToken.ThrowIfCancellationRequested();

    var settings = cacheOptions.Value;
    var redisKey = FormatKey(settings.KeyPrefix, key);
    try
    {
      var database = multiplexer.GetDatabase(settings.Redis.Database);
      var result = await database.StringGetWithExpiryAsync(redisKey);
      if (result.Value.IsNullOrEmpty) return (CacheLookup<T>.Miss, null);

      byte[]? bytes = result.Value;
      if (bytes is null || !serializer.TryDeserialize<T>(bytes, out var deserialized) || deserialized is null)
      {
        logger.LogWarning("Cache entry {RedisKey} could not be deserialized as {Type}; evicting corrupt entry", redisKey, typeof(T).Name);
        await TryDeleteCorruptKeyAsync(database, redisKey);
        return (CacheLookup<T>.Miss, null);
      }

      return (CacheLookup<T>.Hit(deserialized), result.Expiry);
    }
    catch (Exception exception) when (settings.FailOpen && IsTransientRedisError(exception))
    {
      logger.LogWarning(exception, "Redis cache read failed for key {RedisKey}; failing open as cache miss", redisKey);
      return (CacheLookup<T>.Miss, null);
    }
  }

  public async ValueTask SetAsync<T>(string key, T value, TimeSpan timeToLive, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key) || value is null || timeToLive <= TimeSpan.Zero) return;
    cancellationToken.ThrowIfCancellationRequested();

    var settings = cacheOptions.Value;
    var redisKey = FormatKey(settings.KeyPrefix, key);
    try
    {
      var payload = serializer.Serialize(value);
      var database = multiplexer.GetDatabase(settings.Redis.Database);
      await database.StringSetAsync(redisKey, payload, new Expiration(timeToLive));
    }
    catch (Exception exception) when (settings.FailOpen && IsTransientRedisError(exception))
    {
      logger.LogWarning(exception, "Redis cache write failed for key {RedisKey}; continuing without caching", redisKey);
    }
  }

  public async ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key)) return;
    cancellationToken.ThrowIfCancellationRequested();

    var settings = cacheOptions.Value;
    var redisKey = FormatKey(settings.KeyPrefix, key);
    try
    {
      var database = multiplexer.GetDatabase(settings.Redis.Database);
      await database.KeyDeleteAsync(redisKey);
    }
    catch (Exception exception) when (settings.FailOpen && IsTransientRedisError(exception))
    {
      logger.LogWarning(exception, "Redis cache delete failed for key {RedisKey}; ignoring due to FailOpen", redisKey);
    }
  }

  private async Task TryDeleteCorruptKeyAsync(IDatabase database, string redisKey)
  {
    try { await database.KeyDeleteAsync(redisKey, CommandFlags.FireAndForget); }
    catch { /* Best-effort cleanup of corrupt payload. */ }
  }

  private static string FormatKey(string? prefix, string key) => CacheKeyNormalizer.Format(prefix, KeyScope, key);

  private static bool IsTransientRedisError(Exception exception) =>
    exception is RedisException or TimeoutException;
}
