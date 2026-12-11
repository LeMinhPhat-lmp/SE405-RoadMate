using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Alerts.Implements;

/// <summary>Leases due alerts atomically (safe with several instances), then repeats each in its OWN scope so one bad alert cannot block the rest.</summary>
public class AlertRepeatProcessor(IAlertRepository alertRepository, IIsolatedExecutor isolatedExecutor, IOptions<AlertOptions> alertOptions, TimeProvider timeProvider, ILogger<AlertRepeatProcessor> logger) : IAlertRepeatProcessor
{
  public async Task<int> ProcessDueAsync(string workerId, CancellationToken cancellationToken)
  {
    var settings = alertOptions.Value;
    var claimedAlertIds = await alertRepository.ClaimDueForRepeatAsync(workerId, timeProvider.GetUtcNow(), TimeSpan.FromSeconds(Math.Max(30, settings.WorkerPollSeconds * 4)), 20, cancellationToken);
    foreach (var alertId in claimedAlertIds)
    {
      try { await isolatedExecutor.RunAsync<IAlertRepeatService>(alertRepeatService => alertRepeatService.RepeatAsync(alertId, cancellationToken), cancellationToken); }
      catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested) { logger.LogError(exception, "Lặp cảnh báo {AlertId} lỗi, sẽ thử lại sau", alertId); }
    }
    return claimedAlertIds.Count;
  }
}
