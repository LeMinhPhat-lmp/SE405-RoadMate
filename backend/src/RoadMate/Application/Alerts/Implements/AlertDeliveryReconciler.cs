using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Domain.Alerts;

namespace RoadMate.Application.Alerts.Implements;

public sealed class AlertDeliveryReconciler(
  IAlertRepository alertRepository,
  INotificationPlanner notificationPlanner,
  IUserRepository userRepository) : IAlertDeliveryReconciler
{
  public async Task ReconcileDeliveredAsync(Guid alertId, DateTimeOffset deliveredAt, CancellationToken cancellationToken)
  {
    var freshAlert = await alertRepository.GetByIdAsync(alertId, shouldTrackChanges: true, cancellationToken);
    if (freshAlert is null) return;

    if (freshAlert.IsOpen)
    {
      freshAlert.MarkDelivered(deliveredAt);
    }
    else if (freshAlert.NotifiesContacts)
    {
      await notificationPlanner.PlanAsync(freshAlert, NotificationKind.Closed, 0, deliveredAt, cancellationToken);
    }
  }

  public Task ClearDeadPushTokenAsync(string fcmToken, CancellationToken cancellationToken) =>
    userRepository.ClearFcmTokenAsync(fcmToken, cancellationToken);
}
