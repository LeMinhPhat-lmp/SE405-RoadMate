using RoadMate.Application.Monitoring;
using Microsoft.Extensions.Options;
using RoadMate.Application.Monitoring.Interfaces;

namespace RoadMate.Api.Workers;

/// <summary>Phát hiện mất tín hiệu và về trễ cho các chuyến đang chạy.</summary>
public class TripMonitorWorker(IServiceScopeFactory serviceScopeFactory, ILogger<TripMonitorWorker> logger, IOptions<SafetyOptions> safetyOptions)
  : PeriodicWorker(serviceScopeFactory, logger)
{
  protected override string Name => nameof(TripMonitorWorker);
  protected override TimeSpan Interval => TimeSpan.FromSeconds(Math.Max(5, safetyOptions.Value.MonitorIntervalSeconds));
  protected override Task RunAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken) =>
    serviceProvider.GetRequiredService<ITripMonitorService>().RunOnceAsync(cancellationToken);
}
