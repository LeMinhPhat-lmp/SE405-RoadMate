using RoadMate.Domain.Alerts;

namespace RoadMate.Application.Abstractions.Persistence;

public interface INotificationDeliveryRepository : IGenericRepository<NotificationDelivery>
{
  Task<bool> IsAcknowledgedAsync(NotificationDelivery delivery, CancellationToken cancellationToken);
  Task<bool> ExistsAsync(Guid alertId, NotificationKind notificationKind, int sequence, CancellationToken cancellationToken = default);
  /// <summary>
  /// Sweeps expired Processing rows that exhausted <paramref name="maxAttempts"/> to Failed, then atomically claims due rows
  /// (Queued &amp; due, or Processing with an expired lease, with Attempts &lt; <paramref name="maxAttempts"/>) via FOR UPDATE SKIP LOCKED.
  /// Returns only IDs so each row can be processed in its own isolated scope.
  /// </summary>
  Task<IReadOnlyList<Guid>> ClaimDueAsync(string workerId, DateTimeOffset currentTime, TimeSpan leaseDuration, int batchSize, int maxAttempts, CancellationToken cancellationToken = default);
  Task<DeliveryContext?> LoadContextAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<NotificationDelivery>> ListByAlertAsync(Guid alertId, CancellationToken cancellationToken = default);
}
