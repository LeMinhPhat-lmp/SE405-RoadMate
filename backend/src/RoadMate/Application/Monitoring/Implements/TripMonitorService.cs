using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts;
using RoadMate.Application.Monitoring.Interfaces;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Monitoring.Implements;

/// <summary>
/// Server-side detection of the two conditions only the server can notice: silence (lost signal) and not coming home (late return).
/// Each trip is checked in its OWN scope so a failing trip never blocks the others.
/// </summary>
public class TripMonitorService(ITripRepository tripRepository, IIsolatedExecutor isolatedExecutor, IDistributedLock distributedLock, ILogger<TripMonitorService> logger) : ITripMonitorService
{
  public Task RunOnceAsync(CancellationToken cancellationToken) =>
    distributedLock.TryRunWithLockAsync("monitor:trip", async lockCancellationToken =>
    {
      foreach (var tripId in await tripRepository.ListActiveIdsAsync(lockCancellationToken))
      {
        try { await isolatedExecutor.RunAsync<ITripCheckService>(tripCheckService => tripCheckService.CheckAsync(tripId, lockCancellationToken), lockCancellationToken); }
        catch (Exception exception) when (exception is not OperationCanceledException || !lockCancellationToken.IsCancellationRequested) { logger.LogError(exception, "Giám sát chuyến {TripId} lỗi, bỏ qua và tiếp tục chuyến khác", tripId); }
      }
    }, cancellationToken);
}
