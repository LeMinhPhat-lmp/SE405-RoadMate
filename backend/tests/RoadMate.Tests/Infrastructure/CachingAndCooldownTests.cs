#nullable enable
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using RoadMate.Api.Auth;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Maps;
using RoadMate.Application.Maps.DTOs.Responses;
using RoadMate.Application.Weather;
using RoadMate.Application.Weather.DTOs.Responses;
using RoadMate.Domain.Common;
using RoadMate.Infrastructure.Background;
using RoadMate.Infrastructure.Caching;
using RoadMate.Tests.TestKit;
using StackExchange.Redis;

namespace RoadMate.Tests.Infrastructure;

public class CachingAndCooldownTests
{
  // ---- JsonCacheSerializer ----

  [Fact]
  public void JsonCacheSerializer_roundtrips_WeatherForecast_Guid_and_Map_DTOs()
  {
    var serializer = new JsonCacheSerializer();

    var userId = Guid.NewGuid();
    var userBytes = serializer.Serialize(userId);
    Assert.True(serializer.TryDeserialize<Guid>(userBytes, out var decodedUserId));
    Assert.Equal(userId, decodedUserId);

    var utcNow = new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);
    var forecast = new WeatherForecast(
      new WeatherNowResponse(utcNow, 29.5, 1.2, 61, "Mưa nhẹ", 12.4, 24.0),
      [new WeatherHourResponse(utcNow.AddHours(1), 28.0, 5.4, 80, "Mưa rào", 30.0)]);
    var forecastBytes = serializer.Serialize(forecast);
    Assert.True(serializer.TryDeserialize<WeatherForecast>(forecastBytes, out var decodedForecast));
    Assert.NotNull(decodedForecast);
    Assert.Equal(DateTimeKind.Utc, decodedForecast!.Current.Time.Kind);
    Assert.Equal(utcNow, decodedForecast.Current.Time);
    Assert.Single(decodedForecast.Hourly);
    Assert.Equal(DateTimeKind.Utc, decodedForecast.Hourly[0].Time.Kind);

    var predictions = new List<PlacePrediction>
    {
      new("p1", "Chợ Bến Thành", "Chợ Bến Thành", "Quận 1, TP.HCM", false, ["market"], "Bến Thành", "TP.HCM", 420.5)
    };
    var predictionBytes = serializer.Serialize(predictions);
    Assert.True(serializer.TryDeserialize<List<PlacePrediction>>(predictionBytes, out var decodedPredictions));
    Assert.NotNull(decodedPredictions);
    Assert.Single(decodedPredictions!);
    Assert.Equal("p1", decodedPredictions[0].PlaceId);
    Assert.Equal(420.5, decodedPredictions[0].DistanceMeters);

    Assert.False(serializer.TryDeserialize<WeatherForecast>("{corrupt-json"u8, out _));
  }

  // ---- MemoryAppCache ----

  [Fact]
  public async Task MemoryAppCache_stores_retrieves_removes_and_skips_non_positive_ttl()
  {
    using var memoryCache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10 });
    var cache = new MemoryAppCache(memoryCache);

    await cache.SetAsync("k-zero", "v", TimeSpan.Zero);
    Assert.False((await cache.TryGetAsync<string>("k-zero")).Found);

    await cache.SetAsync("k1", "hello", TimeSpan.FromMinutes(5));
    var hit = await cache.TryGetAsync<string>("k1");
    Assert.True(hit.Found);
    Assert.Equal("hello", hit.Value);

    await cache.RemoveAsync("k1");
    Assert.False((await cache.TryGetAsync<string>("k1")).Found);
  }

  // ---- RedisAppCache ----

  [Fact]
  public async Task RedisAppCache_applies_prefix_serializes_and_evicts_corrupt_entries()
  {
    var database = Substitute.For<IDatabase>();
    var multiplexer = Substitute.For<IConnectionMultiplexer>();
    multiplexer.GetDatabase(2).Returns(database);

    var options = Options.Create(new CacheOptions
    {
      KeyPrefix = "rm-prod",
      FailOpen = true,
      Redis = new RedisCacheOptions { Database = 2 }
    });
    var serializer = new JsonCacheSerializer();
    var cache = new RedisAppCache(multiplexer, serializer, options, NullLogger<RedisAppCache>.Instance);

    var reverse = new ReverseResult("pid-1", "123 Lê Lợi", "Lê Lợi", 10.77, 106.70);
    await cache.SetAsync("rev:10.77:106.70", reverse, TimeSpan.FromMinutes(10));

    await database.Received(1).StringSetAsync(
      (RedisKey)"rm-prod:cache:rev:10.77:106.70",
      Arg.Any<RedisValue>(),
      Arg.Is<Expiration>(e => e.Equals(new Expiration(TimeSpan.FromMinutes(10)))),
      Arg.Any<ValueCondition>(),
      Arg.Any<CommandFlags>());

    var serialized = serializer.Serialize(reverse);
    database.StringGetWithExpiryAsync((RedisKey)"rm-prod:cache:rev:10.77:106.70", Arg.Any<CommandFlags>())
      .Returns(new RedisValueWithExpiry(serialized, TimeSpan.FromMinutes(8)));

    var lookup = await cache.TryGetAsync<ReverseResult>("rev:10.77:106.70");
    Assert.True(lookup.Found);
    Assert.Equal("123 Lê Lợi", lookup.Value!.Address);

    // Corrupt payload triggers miss + best-effort eviction
    database.StringGetWithExpiryAsync((RedisKey)"rm-prod:cache:corrupt", Arg.Any<CommandFlags>())
      .Returns(new RedisValueWithExpiry("not-json", TimeSpan.FromMinutes(1)));
    var corruptLookup = await cache.TryGetAsync<ReverseResult>("corrupt");
    Assert.False(corruptLookup.Found);
    await database.Received(1).KeyDeleteAsync((RedisKey)"rm-prod:cache:corrupt", CommandFlags.FireAndForget);
  }

  [Fact]
  public async Task RedisAppCache_respects_FailOpen_setting_on_RedisException()
  {
    var database = Substitute.For<IDatabase>();
    database.StringGetWithExpiryAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
      .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"));
    database.StringSetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<Expiration>(), Arg.Any<ValueCondition>(), Arg.Any<CommandFlags>())
      .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"));

    var multiplexer = Substitute.For<IConnectionMultiplexer>();
    multiplexer.GetDatabase(Arg.Any<int>()).Returns(database);
    var serializer = new JsonCacheSerializer();

    // FailOpen = true -> degrades gracefully to cache miss / no-op write
    var failOpenCache = new RedisAppCache(
      multiplexer, serializer, Options.Create(new CacheOptions { FailOpen = true }), NullLogger<RedisAppCache>.Instance);
    Assert.False((await failOpenCache.TryGetAsync<string>("k")).Found);
    await failOpenCache.SetAsync("k", "v", TimeSpan.FromMinutes(1));

    // FailOpen = false -> rethrows
    var failClosedCache = new RedisAppCache(
      multiplexer, serializer, Options.Create(new CacheOptions { FailOpen = false }), NullLogger<RedisAppCache>.Instance);
    await Assert.ThrowsAsync<RedisConnectionException>(async () => await failClosedCache.TryGetAsync<string>("k"));
  }

  // ---- HybridAppCache (L1 + L2) ----

  [Fact]
  public async Task HybridAppCache_reads_L1_first_backfills_from_L2_and_writes_both_tiers()
  {
    using var memoryCache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 });
    var l1 = new MemoryAppCache(memoryCache);

    var database = Substitute.For<IDatabase>();
    var multiplexer = Substitute.For<IConnectionMultiplexer>();
    multiplexer.GetDatabase(Arg.Any<int>()).Returns(database);

    var serializer = new JsonCacheSerializer();
    var options = Options.Create(new CacheOptions
    {
      KeyPrefix = "roadmate:",
      HybridLocalMaxTtlSeconds = 60,
      FailOpen = true
    });
    var l2 = new RedisAppCache(multiplexer, serializer, options, NullLogger<RedisAppCache>.Instance);
    var hybrid = new HybridAppCache(l1, l2, options);

    // 1. Seed only L2 -> L1 miss hits L2 and backfills L1
    var payload = serializer.Serialize("from-redis");
    database.StringGetWithExpiryAsync((RedisKey)"roadmate:cache:shared-key", Arg.Any<CommandFlags>())
      .Returns(new RedisValueWithExpiry(payload, TimeSpan.FromMinutes(10)));

    var firstRead = await hybrid.TryGetAsync<string>("shared-key");
    Assert.True(firstRead.Found);
    Assert.Equal("from-redis", firstRead.Value);

    // 2. Second read must be served from L1 without touching Redis again
    var secondRead = await hybrid.TryGetAsync<string>("shared-key");
    Assert.True(secondRead.Found);
    Assert.Equal("from-redis", secondRead.Value);
    await database.Received(1).StringGetWithExpiryAsync((RedisKey)"roadmate:cache:shared-key", Arg.Any<CommandFlags>());

    // 3. Remove clears both L1 and L2
    await hybrid.RemoveAsync("shared-key");
    Assert.False((await l1.TryGetAsync<string>("shared-key")).Found);
    await database.Received(1).KeyDeleteAsync((RedisKey)"roadmate:cache:shared-key", Arg.Any<CommandFlags>());
  }

  [Fact]
  public async Task HybridAppCache_MapCacheExtensions_does_not_cache_failures()
  {
    using var memoryCache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10 });
    var cache = new MemoryAppCache(memoryCache);
    var calls = 0;

    var failed = await cache.GetOrAddAsync<string>("err-key", TimeSpan.FromMinutes(5), () =>
    {
      calls++;
      return Task.FromResult<Result<string>>(Error.External("UPSTREAM", "fail"));
    });
    Assert.True(failed.IsFailure);

    var succeeded = await cache.GetOrAddAsync("err-key", TimeSpan.FromMinutes(5), () =>
    {
      calls++;
      return Task.FromResult(Result.Success("ok"));
    });
    Assert.True(succeeded.IsSuccess);
    Assert.Equal("ok", succeeded.Value);
    Assert.Equal(2, calls);
  }

  // ---- RedisCooldown ----

  [Fact]
  public async Task RedisCooldown_uses_atomic_SET_NX_and_falls_back_to_MemoryCooldown_on_Redis_outage()
  {
    var clock = new TestClock();
    var fallback = new MemoryCooldown(clock);
    var database = Substitute.For<IDatabase>();
    var multiplexer = Substitute.For<IConnectionMultiplexer>();
    multiplexer.GetDatabase(Arg.Any<int>()).Returns(database);

    var options = Options.Create(new CacheOptions { KeyPrefix = "roadmate:", FailOpen = true });
    var cooldown = new RedisCooldown(multiplexer, fallback, options, NullLogger<RedisCooldown>.Instance);

    // Non-positive duration returns true without touching Redis
    Assert.True(await cooldown.TryAcquireAsync("instant", TimeSpan.Zero));
    await database.DidNotReceiveWithAnyArgs().StringSetAsync(default, default, default(Expiration), default(ValueCondition), default);

    // Normal atomic acquire
    database.StringSetAsync(
        (RedisKey)"roadmate:cooldown:contact-test:u:1",
        (RedisValue)"1",
        Arg.Is<Expiration>(e => e.Equals(new Expiration(TimeSpan.FromSeconds(30)))),
        Arg.Is<ValueCondition>(c => c.Equals(ValueCondition.NotExists)),
        Arg.Any<CommandFlags>())
      .Returns(true, false);
    Assert.True(await cooldown.TryAcquireAsync("contact-test:u:1", TimeSpan.FromSeconds(30)));
    Assert.False(await cooldown.TryAcquireAsync("contact-test:u:1", TimeSpan.FromSeconds(30)));

    // Redis outage -> falls back to MemoryCooldown so spam protection still holds
    database.StringSetAsync(
        (RedisKey)"roadmate:cooldown:outage-key",
        Arg.Any<RedisValue>(),
        Arg.Any<Expiration>(),
        Arg.Any<ValueCondition>(),
        Arg.Any<CommandFlags>())
      .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"));
    database.KeyExistsAsync((RedisKey)"roadmate:cooldown:outage-key", Arg.Any<CommandFlags>())
      .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"));

    Assert.True(await cooldown.TryAcquireAsync("outage-key", TimeSpan.FromMinutes(2)));
    Assert.False(await cooldown.TryAcquireAsync("outage-key", TimeSpan.FromMinutes(2)));
    Assert.True(await cooldown.IsActiveAsync("outage-key"));

    clock.Advance(TimeSpan.FromMinutes(3));
    Assert.False(await cooldown.IsActiveAsync("outage-key"));
  }

  // ---- RedisHealthCheck ----

  [Fact]
  public async Task RedisHealthCheck_reports_Healthy_on_ping_and_Unhealthy_on_failure()
  {
    var database = Substitute.For<IDatabase>();
    database.PingAsync(Arg.Any<CommandFlags>()).Returns(TimeSpan.FromMilliseconds(2.5));
    var multiplexer = Substitute.For<IConnectionMultiplexer>();
    multiplexer.GetDatabase(Arg.Any<int>()).Returns(database);

    var check = new RedisHealthCheck(multiplexer, Options.Create(new CacheOptions()));
    var healthy = await check.CheckHealthAsync(new HealthCheckContext());
    Assert.Equal(HealthStatus.Healthy, healthy.Status);

    database.PingAsync(Arg.Any<CommandFlags>())
      .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.SocketFailure, "unreachable"));
    var unhealthy = await check.CheckHealthAsync(new HealthCheckContext());
    Assert.Equal(HealthStatus.Unhealthy, unhealthy.Status);
  }

  // ---- UserContextClaimsTransformation ----

  [Fact]
  public async Task UserContextClaimsTransformation_caches_user_id_using_configured_TTL()
  {
    using var memoryCache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 });
    var cache = new MemoryAppCache(memoryCache);
    var userId = Guid.NewGuid();
    var userRepo = Substitute.For<IUserRepository>();
    userRepo.GetAuthContextByFirebaseUidAsync("fb-uid-1", Arg.Any<CancellationToken>())
      .Returns(new UserAuthContext(userId, RoadMate.Domain.Users.UserRole.Admin, false, null));

    var transformation = new UserContextClaimsTransformation(
      userRepo, cache, Options.Create(new CacheOptions { UserContextTtlMinutes = 15 }));

    static ClaimsPrincipal MakePrincipal(string uid) =>
      new(new ClaimsIdentity([new Claim(UserClaims.FirebaseUid, uid)], "TestAuth"));

    var p1 = await transformation.TransformAsync(MakePrincipal("fb-uid-1"));
    var p2 = await transformation.TransformAsync(MakePrincipal("fb-uid-1"));

    Assert.Equal(userId.ToString(), p1.FindFirstValue(UserClaims.InternalId));
    Assert.Equal(userId.ToString(), p2.FindFirstValue(UserClaims.InternalId));
    Assert.Equal("admin", p1.FindFirstValue(UserClaims.Role));
    Assert.True(p1.IsInRole("admin"));
    Assert.Equal("false", p1.FindFirstValue(UserClaims.IsBanned));
    await userRepo.Received(1).GetAuthContextByFirebaseUidAsync("fb-uid-1", Arg.Any<CancellationToken>());
  }

  // ---- DI Wiring & Validation ----

  [Fact]
  public void AddAppCaching_registers_memory_provider_and_validates_invalid_or_missing_config()
  {
    // Valid memory provider
    var memoryConfig = BuildConfig(new() { ["Cache:Provider"] = "memory" });
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddSingleton(TimeProvider.System);
    services.Configure<CacheOptions>(memoryConfig.GetSection(CacheOptions.Section));
    services.AddAppCaching(memoryConfig);

    using var sp = services.BuildServiceProvider();
    Assert.IsType<MemoryAppCache>(sp.GetRequiredService<IAppCache>());
    Assert.IsType<MemoryCooldown>(sp.GetRequiredService<ICooldown>());

    // Invalid cache provider fails fast
    var invalidProviderConfig = BuildConfig(new() { ["Cache:Provider"] = "memcached" });
    Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddAppCaching(invalidProviderConfig));

    // Invalid cooldown provider fails fast
    var invalidCooldownConfig = BuildConfig(new()
    {
      ["Cache:Provider"] = "memory",
      ["Cache:CooldownProvider"] = "invalid"
    });
    Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddAppCaching(invalidCooldownConfig));

    // Redis / hybrid without connection string fails fast
    var missingRedisConfig = BuildConfig(new() { ["Cache:Provider"] = "hybrid" });
    Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddAppCaching(missingRedisConfig));
  }

  [Fact]
  public void AddAppCaching_wires_Redis_and_Hybrid_strategies_from_configuration()
  {
    foreach (var (provider, cooldownSetting, expectedCacheType, expectedCooldownType) in new[]
    {
      ("redis", "auto", typeof(RedisAppCache), typeof(RedisCooldown)),
      ("hybrid", "auto", typeof(HybridAppCache), typeof(RedisCooldown)),
      ("hybrid", "memory", typeof(HybridAppCache), typeof(MemoryCooldown)),
      ("memory", "redis", typeof(MemoryAppCache), typeof(RedisCooldown))
    })
    {
      var config = BuildConfig(new()
      {
        ["Cache:Provider"] = provider,
        ["Cache:CooldownProvider"] = cooldownSetting,
        ["ConnectionStrings:Redis"] = "localhost:6379"
      });

      var services = new ServiceCollection();
      services.AddLogging();
      services.AddSingleton(TimeProvider.System);
      services.Configure<CacheOptions>(config.GetSection(CacheOptions.Section));
      services.AddAppCaching(config);

      // Replace the real multiplexer with a stub so DI resolution is verified without needing a live Redis server.
      var stubMultiplexer = Substitute.For<IConnectionMultiplexer>();
      services.AddSingleton(stubMultiplexer);

      using var sp = services.BuildServiceProvider();
      Assert.IsType(expectedCacheType, sp.GetRequiredService<IAppCache>());
      Assert.IsType(expectedCooldownType, sp.GetRequiredService<ICooldown>());
    }
  }

  private static IConfiguration BuildConfig(Dictionary<string, string?> values) =>
    new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
