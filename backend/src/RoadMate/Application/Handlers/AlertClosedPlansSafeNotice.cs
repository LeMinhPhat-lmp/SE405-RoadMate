using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>Alert closed after contacts were notified → plan the "đã an toàn / có tín hiệu trở lại" notices (same transaction).</summary>
public sealed class AlertClosedPlansSafeNotice(IAlertRepository alertRepository, INotificationDeliveryRepository notificationDeliveryRepository, INotificationPlanner notificationPlanner) : IDomainEventHandler<AlertClosed>
{
  public async Task HandleAsync(AlertClosed alertClosedEvent, CancellationToken cancellationToken)
  {
    if (!alertClosedEvent.WasNotified) return;
    // Only tell relatives "safe" if they were really told about the alert (something was actually sent, not just planned or simulated).
    if (!(await notificationDeliveryRepository.ListByAlertAsync(alertClosedEvent.AlertId, cancellationToken)).Any(delivery => delivery.Status == DeliveryStatus.Sent && delivery.Kind != NotificationKind.Closed)) return;
    var alert = await alertRepository.GetByIdAsync(alertClosedEvent.AlertId, cancellationToken: cancellationToken);
    if (alert is not null) await notificationPlanner.PlanAsync(alert, NotificationKind.Closed, 0, alertClosedEvent.OccurredAt, cancellationToken);
  }
}
