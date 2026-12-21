using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Caching;
using StackExchange.Redis;

namespace RoadMate.Infrastructure.Caching;

/// <summary>Readiness health check that pings Redis when Redis caching or cooldown is enabled.</summary>
public sealed class RedisHealthCheck(IConnectionMultiplexer multiplexer, IOptions<CacheOptions> cacheOptions) : IHealthCheck
{
  public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
  {
    try
    {
      cancellationToken.ThrowIfCancellationRequested();
      var database = multiplexer.GetDatabase(cacheOptions.Value.Redis.Database);
      var latency = await database.PingAsync();
      return HealthCheckResult.Healthy($"Redis responded in {latency.TotalMilliseconds:0.#} ms.");
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      return HealthCheckResult.Unhealthy("Redis ping failed.", exception);
    }
  }
}
