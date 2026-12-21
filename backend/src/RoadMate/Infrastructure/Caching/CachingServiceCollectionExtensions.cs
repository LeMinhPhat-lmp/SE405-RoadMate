using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Infrastructure.Background;
using StackExchange.Redis;

namespace RoadMate.Infrastructure.Caching;

/// <summary>
/// Composition module for caching (<see cref="IAppCache"/>) and cooldown (<see cref="ICooldown"/>) strategies.
/// Supports <c>memory</c>, <c>redis</c>, and <c>hybrid</c> (L1 memory + L2 Redis) via <see cref="CacheOptions"/>.
/// </summary>
public static class CachingServiceCollectionExtensions
{
  public static IServiceCollection AddAppCaching(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    var options = configuration.GetSection(CacheOptions.Section).Get<CacheOptions>() ?? new CacheOptions();
    var cacheProvider = NormalizeProvider(options.Provider, CacheProviders.Memory);
    var cooldownProvider = ResolveCooldownProvider(options.CooldownProvider, cacheProvider);

    ValidateProviders(cacheProvider, cooldownProvider);

    var memorySizeLimit = Math.Max(1, options.MemorySizeLimit);
    services.AddMemoryCache(memoryCacheOptions => memoryCacheOptions.SizeLimit = memorySizeLimit);
    services.AddSingleton<ICacheSerializer, JsonCacheSerializer>();
    services.AddSingleton<MemoryAppCache>();
    services.AddSingleton<MemoryCooldown>();

    var requiresRedis = cacheProvider is CacheProviders.Redis or CacheProviders.Hybrid
      || cooldownProvider == CooldownProviders.Redis;

    if (requiresRedis && !EF.IsDesignTime)
    {
      var redisConnectionString = ResolveRedisConnectionString(configuration, options);
      if (string.IsNullOrWhiteSpace(redisConnectionString))
      {
        throw new InvalidOperationException(
          $"Cache:Provider='{cacheProvider}' / Cache:CooldownProvider='{cooldownProvider}' yêu cầu cấu hình Cache:Redis:ConnectionString hoặc ConnectionStrings:Redis.");
      }

      var redisConfig = BuildRedisConfiguration(redisConnectionString, options);
      services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConfig));
      services.AddSingleton<RedisAppCache>();
      services.AddHealthChecks().AddCheck<RedisHealthCheck>("redis", failureStatus: HealthStatus.Unhealthy, tags: ["ready"]);
    }

    if (EF.IsDesignTime)
    {
      services.AddSingleton<IAppCache>(sp => sp.GetRequiredService<MemoryAppCache>());
      services.AddSingleton<ICooldown>(sp => sp.GetRequiredService<MemoryCooldown>());
      return services;
    }

    switch (cacheProvider)
    {
      case CacheProviders.Memory:
        services.AddSingleton<IAppCache>(sp => sp.GetRequiredService<MemoryAppCache>());
        break;
      case CacheProviders.Redis:
        services.AddSingleton<IAppCache>(sp => sp.GetRequiredService<RedisAppCache>());
        break;
      case CacheProviders.Hybrid:
        services.AddSingleton<HybridAppCache>();
        services.AddSingleton<IAppCache>(sp => sp.GetRequiredService<HybridAppCache>());
        break;
    }

    if (cooldownProvider == CooldownProviders.Redis)
    {
      services.AddSingleton<ICooldown, RedisCooldown>();
    }
    else
    {
      services.AddSingleton<ICooldown>(sp => sp.GetRequiredService<MemoryCooldown>());
    }

    return services;
  }

  public static string ResolveRedisConnectionString(IConfiguration configuration, CacheOptions? options = null)
  {
    var fromOptions = options?.Redis.ConnectionString ?? configuration["Cache:Redis:ConnectionString"];
    if (!string.IsNullOrWhiteSpace(fromOptions)) return fromOptions.Trim();
    return (configuration.GetConnectionString("Redis") ?? string.Empty).Trim();
  }

  public static string ResolveCooldownProvider(string? configuredCooldownProvider, string normalizedCacheProvider)
  {
    var normalized = NormalizeProvider(configuredCooldownProvider, CooldownProviders.Auto);
    if (normalized != CooldownProviders.Auto) return normalized;
    return normalizedCacheProvider is CacheProviders.Redis or CacheProviders.Hybrid
      ? CooldownProviders.Redis
      : CooldownProviders.Memory;
  }

  private static string NormalizeProvider(string? value, string fallback) =>
    string.IsNullOrWhiteSpace(value) ? fallback : value.Trim().ToLowerInvariant();

  private static void ValidateProviders(string cacheProvider, string cooldownProvider)
  {
    if (cacheProvider is not (CacheProviders.Memory or CacheProviders.Redis or CacheProviders.Hybrid))
    {
      throw new InvalidOperationException(
        $"Cache:Provider '{cacheProvider}' không hợp lệ. Giá trị được hỗ trợ: '{CacheProviders.Memory}', '{CacheProviders.Redis}', '{CacheProviders.Hybrid}'.");
    }

    if (cooldownProvider is not (CooldownProviders.Memory or CooldownProviders.Redis))
    {
      throw new InvalidOperationException(
        $"Cache:CooldownProvider '{cooldownProvider}' không hợp lệ. Giá trị được hỗ trợ: '{CooldownProviders.Auto}', '{CooldownProviders.Memory}', '{CooldownProviders.Redis}'.");
    }
  }

  private static ConfigurationOptions BuildRedisConfiguration(string connectionString, CacheOptions options)
  {
    var config = ConfigurationOptions.Parse(connectionString, ignoreUnknown: true);
    config.DefaultDatabase ??= options.Redis.Database;
    config.ConnectTimeout = Math.Clamp(options.Redis.ConnectTimeoutMs, 500, 60_000);
    config.SyncTimeout = Math.Clamp(options.Redis.OperationTimeoutMs, 250, 30_000);
    config.AsyncTimeout = Math.Clamp(options.Redis.OperationTimeoutMs, 250, 30_000);
    config.AbortOnConnectFail = options.Redis.AbortOnConnectFail;
    return config;
  }
}
