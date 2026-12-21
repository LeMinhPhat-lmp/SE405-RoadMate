using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Infrastructure.Caching;
using StackExchange.Redis;

namespace RoadMate.Infrastructure.Background;

/// <summary>
/// Distributed atomic cooldown backed by Redis (<c>SET key 1 PX duration NX</c>).
/// When <see cref="CacheOptions.FailOpen"/> is enabled, transient Redis failures gracefully degrade
/// to the injected <see cref="MemoryCooldown"/> so rate/spam protection stays active per instance.
/// </summary>
public sealed class RedisCooldown(
  IConnectionMultiplexer multiplexer,
  MemoryCooldown fallback,
  IOptions<CacheOptions> cacheOptions,
  ILogger<RedisCooldown> logger) : ICooldown
{
  private const string KeyScope = "cooldown";
  private static readonly RedisValue MarkerValue = "1";

  public async ValueTask<bool> IsActiveAsync(string key, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key)) return false;
    cancellationToken.ThrowIfCancellationRequested();

    var settings = cacheOptions.Value;
    var redisKey = FormatKey(settings.KeyPrefix, key);
    try
    {
      var database = multiplexer.GetDatabase(settings.Redis.Database);
      return await database.KeyExistsAsync(redisKey);
    }
    catch (Exception exception) when (settings.FailOpen && IsTransientRedisError(exception))
    {
      logger.LogWarning(exception, "Redis cooldown lookup failed for key {RedisKey}; falling back to in-memory cooldown", redisKey);
      return await fallback.IsActiveAsync(key, cancellationToken);
    }
  }

  public async ValueTask<bool> TryAcquireAsync(string key, TimeSpan duration, CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrEmpty(key)) return false;
    if (duration <= TimeSpan.Zero) return true;
    cancellationToken.ThrowIfCancellationRequested();

    var settings = cacheOptions.Value;
    var redisKey = FormatKey(settings.KeyPrefix, key);
    try
    {
      var database = multiplexer.GetDatabase(settings.Redis.Database);
      return await database.StringSetAsync(redisKey, MarkerValue, new Expiration(duration), ValueCondition.NotExists);
    }
    catch (Exception exception) when (settings.FailOpen && IsTransientRedisError(exception))
    {
      logger.LogWarning(exception, "Redis cooldown acquire failed for key {RedisKey}; falling back to in-memory cooldown", redisKey);
      return await fallback.TryAcquireAsync(key, duration, cancellationToken);
    }
  }

  private static string FormatKey(string? prefix, string key) => CacheKeyNormalizer.Format(prefix, KeyScope, key);

  private static bool IsTransientRedisError(Exception exception) =>
    exception is RedisException or TimeoutException;
}
