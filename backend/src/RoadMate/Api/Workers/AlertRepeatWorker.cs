using RoadMate.Application.Alerts;
using Microsoft.Extensions.Options;
using RoadMate.Application.Alerts.Interfaces;

namespace RoadMate.Api.Workers;

/// <summary>Lặp gửi cảnh báo đến hạn (phương án dự phòng khi app offline).</summary>
public class AlertRepeatWorker(IServiceScopeFactory serviceScopeFactory, ILogger<AlertRepeatWorker> logger, IOptions<AlertOptions> alertOptions)
  : PeriodicWorker(serviceScopeFactory, logger)
{
  private readonly string _workerId = WorkerIdentity.New("repeat");
  protected override string Name => nameof(AlertRepeatWorker);
  protected override TimeSpan Interval => TimeSpan.FromSeconds(Math.Max(5, alertOptions.Value.WorkerPollSeconds));
  protected override Task RunAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken) =>
    serviceProvider.GetRequiredService<IAlertRepeatProcessor>().ProcessDueAsync(_workerId, cancellationToken);
}
