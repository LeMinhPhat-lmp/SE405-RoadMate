using RoadMate.Domain.Alerts;

namespace RoadMate.Application.Abstractions.Persistence;

public interface INotificationDeliveryRepository : IGenericRepository<NotificationDelivery>
{
  Task<bool> ExistsAsync(Guid alertId, NotificationKind notificationKind, int sequence, CancellationToken cancellationToken = default);
  /// <summary>Atomically claims due rows (Queued &amp; due, or Processing with an expired lease) with FOR UPDATE SKIP LOCKED; returns them tracked and already in Processing.</summary>
  Task<IReadOnlyList<NotificationDelivery>> ClaimDueAsync(string workerId, DateTimeOffset currentTime, TimeSpan leaseDuration, int batchSize, CancellationToken cancellationToken = default);
  Task<DeliveryContext?> LoadContextAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<NotificationDelivery>> ListByAlertAsync(Guid alertId, CancellationToken cancellationToken = default);
}
