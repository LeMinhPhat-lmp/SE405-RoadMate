namespace RoadMate.Application.Abstractions.Caching;

/// <summary>Supported cache provider names for <see cref="CacheOptions.Provider"/>.</summary>
public static class CacheProviders
{
  public const string Memory = "memory";
  public const string Redis = "redis";
  public const string Hybrid = "hybrid";
}

/// <summary>Supported cooldown provider names for <see cref="CacheOptions.CooldownProvider"/>.</summary>
public static class CooldownProviders
{
  public const string Auto = "auto";
  public const string Memory = "memory";
  public const string Redis = "redis";
}

/// <summary>Configuration for application caching (Memory, Redis, or Hybrid L1+L2) and distributed cooldowns.</summary>
public sealed class CacheOptions
{
  public const string Section = "Cache";

  /// <summary>Cache strategy: "memory", "redis", or "hybrid" (L1 memory + L2 Redis).</summary>
  public string Provider { get; set; } = CacheProviders.Memory;

  /// <summary>Cooldown strategy: "auto" (follows Provider), "memory", or "redis".</summary>
  public string CooldownProvider { get; set; } = CooldownProviders.Auto;

  /// <summary>Key prefix applied to Redis keys to avoid collisions on shared instances.</summary>
  public string KeyPrefix { get; set; } = "roadmate:";

  /// <summary>Maximum number of entries kept in the L1 in-memory cache.</summary>
  public int MemorySizeLimit { get; set; } = 10_000;

  /// <summary>Maximum L1 TTL in seconds when running in hybrid mode (0 = use the entry's full TTL).</summary>
  public int HybridLocalMaxTtlSeconds { get; set; } = 300;

  /// <summary>TTL in minutes for caching Firebase UID to internal user ID lookups.</summary>
  public int UserContextTtlMinutes { get; set; } = 10;

  /// <summary>Maximum entries kept in the in-memory cooldown table before pruning expired keys.</summary>
  public int CooldownMaxEntries { get; set; } = 10_000;

  /// <summary>When true, Redis transport/timeout failures degrade gracefully instead of failing requests.</summary>
  public bool FailOpen { get; set; } = true;

  /// <summary>Redis connection settings used when Provider is "redis"/"hybrid" or CooldownProvider is "redis".</summary>
  public RedisCacheOptions Redis { get; set; } = new();
}

public sealed class RedisCacheOptions
{
  /// <summary>StackExchange.Redis connection string (falls back to ConnectionStrings:Redis when blank).</summary>
  public string ConnectionString { get; set; } = "";

  /// <summary>Logical Redis database index (0..15).</summary>
  public int Database { get; set; } = 0;

  /// <summary>TCP connect timeout in milliseconds.</summary>
  public int ConnectTimeoutMs { get; set; } = 5_000;

  /// <summary>Command timeout in milliseconds (applied to sync and async operations).</summary>
  public int OperationTimeoutMs { get; set; } = 2_000;

  /// <summary>Whether startup should abort if Redis is not immediately reachable.</summary>
  public bool AbortOnConnectFail { get; set; } = false;
}
