using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Monitoring.Interfaces;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Monitoring.Implements;

public class TripCheckService(ITripRepository tripRepository, IAlertRepository alertRepository, IAlertRaiser alertRaiser, IPushNotifier pushNotifier, IUnitOfWork unitOfWork,
  IOptions<SafetyOptions> safetyOptions, TimeProvider timeProvider, ILogger<TripCheckService> logger) : ITripCheckService
{
  public async Task CheckAsync(Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetActiveWithLiveAsync(tripId, cancellationToken);
    if (trip is null) return;
    var currentTime = timeProvider.GetUtcNow();
    await CheckLostSignalAsync(trip, currentTime, cancellationToken);
    await CheckLateReturnAsync(trip, currentTime, cancellationToken);
  }

  /// <summary>No heartbeat/GPS for too long → lostSignal alert (auto-closed when data returns: LocationReported handler).</summary>
  private async Task CheckLostSignalAsync(Trip trip, DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    var lastSeenAt = trip.Live?.UpdatedAt ?? trip.StartTime ?? currentTime;
    if (currentTime - lastSeenAt < TimeSpan.FromMinutes(safetyOptions.Value.LostSignalMinutes)) return;
    if (trip.LostSignalAlertOpen || await alertRepository.HasOpenAsync(trip.Id, AlertType.LostSignal, cancellationToken)) return;
    var idempotencyKey = $"sys-lostSignal-{trip.Id:N}-{lastSeenAt.ToUnixTimeSeconds()}";
    var wasRaised = await RaiseAsync(trip, AlertType.LostSignal, idempotencyKey, currentTime, cancellationToken);
    logger.LogWarning("Chuyến {TripId} mất tín hiệu từ {LastSeen:o}: {Result}", trip.Id, lastSeenAt, wasRaised ? "đã tạo cảnh báo" : "không tạo được");
  }

  /// <summary>Past expected return + grace: remind the owner first; only after the response window SMS the relatives.</summary>
  private async Task CheckLateReturnAsync(Trip trip, DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    if (trip.ExpectedReturnTime is not { } expectedReturnTime) return;
    if (currentTime < expectedReturnTime.AddMinutes(safetyOptions.Value.LateReturnGraceMinutes)) return;
    if (trip.LateReturnRemindedAt is not { } remindedAt)
    {
      trip.MarkLateReturnReminded(currentTime);
      await unitOfWork.SaveChangesAsync(cancellationToken);
      await RemindOwnerAsync(trip, cancellationToken);
      return;
    }
    if (currentTime - remindedAt < TimeSpan.FromMinutes(safetyOptions.Value.LateReturnOwnerResponseMinutes)) return;
    if (await alertRepository.ExistsSinceAsync(trip.Id, AlertType.LateReturn, remindedAt, cancellationToken)) return;
    var idempotencyKey = $"sys-lateReturn-{trip.Id:N}-{remindedAt.ToUnixTimeSeconds()}";
    var wasRaised = await RaiseAsync(trip, AlertType.LateReturn, idempotencyKey, currentTime, cancellationToken);
    logger.LogWarning("Chuyến {TripId} về trễ và chủ chuyến không phản hồi: {Result}", trip.Id, wasRaised ? "đã báo người thân" : "không tạo được");
  }

  private async Task<bool> RaiseAsync(Trip trip, AlertType alertType, string clientRequestId, DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    var locationResult = trip.Live is { } tripLive ? GeoPoint.Create(tripLive.Lat, tripLive.Lng) : GeoPoint.Create(trip.OriginLat, trip.OriginLng);
    if (locationResult.IsFailure) return false;
    var raiseAlertCommand = new RaiseAlertCommand(trip.Id, trip.OwnerId, ClientRequestId.Create(clientRequestId).Value, alertType, locationResult.Value, trip.Live?.Battery, null);
    return (await alertRaiser.RaiseAsync(raiseAlertCommand, currentTime, cancellationToken)).IsSuccess;
  }

  private async Task RemindOwnerAsync(Trip trip, CancellationToken cancellationToken)
  {
    var sentNotificationCount = await pushNotifier.NotifyUsersAsync([trip.OwnerId], new PushContent("RoadMate: bạn đã quá giờ dự kiến về",
      "Bạn có ổn không? Hãy mở app để cập nhật giờ về hoặc kết thúc chuyến, nếu không người thân sẽ được báo.",
      new Dictionary<string, string> { ["type"] = "late_return_reminder", ["tripId"] = trip.Id.ToString() }), cancellationToken);
    if (sentNotificationCount == 0) logger.LogWarning("Chuyến {TripId} quá giờ về nhưng không nhắc được chủ chuyến (chưa có FCM token hoặc gửi lỗi)", trip.Id);
  }
}
