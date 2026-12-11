namespace RoadMate.Application.Alerts.Interfaces;

/// <summary>Reconciles an alert's state after an outbox delivery succeeds (marks delivered if open, or queues safe notice if closed in flight).</summary>
public interface IAlertDeliveryReconciler
{
  Task ReconcileDeliveredAsync(Guid alertId, DateTimeOffset deliveredAt, CancellationToken cancellationToken);
  Task ClearDeadPushTokenAsync(string fcmToken, CancellationToken cancellationToken);
}
