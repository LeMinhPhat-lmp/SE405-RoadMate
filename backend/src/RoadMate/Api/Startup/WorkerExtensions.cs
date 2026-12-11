using RoadMate.Api.Workers;

namespace RoadMate.Api.Startup;

public static class WorkerExtensions
{
    /// <summary>Background jobs run in the API process unless Workers:Enabled=false. Outbox/repeat claims are lease-based,
    /// and monitor ticks acquire PostgreSQL advisory locks so multi-instance deployments do not emit duplicate alerts.</summary>
    public static IServiceCollection AddAppWorkers(this IServiceCollection services, IConfiguration? configuration = null)
    {
      if (configuration is not null && !configuration.GetValue("Workers:Enabled", true)) return services;
      return services
        .AddHostedService<OutboxWorker>()
        .AddHostedService<AlertRepeatWorker>()
        .AddHostedService<TripMonitorWorker>()
        .AddHostedService<GroupMonitorWorker>()
        .AddHostedService<WeatherWatchWorker>();
    }
}
