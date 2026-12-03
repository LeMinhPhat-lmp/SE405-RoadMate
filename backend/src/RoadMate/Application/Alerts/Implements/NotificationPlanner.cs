using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Alerts.Implements;

public class NotificationPlanner(IEmergencyContactRepository emergencyContactRepository, IAlertAckRepository alertAckRepository, INotificationDeliveryRepository notificationDeliveryRepository,
  ISimulationGate simulationGate, IOptions<AlertOptions> alertOptions) : INotificationPlanner
{
  public async Task<PlanResult> PlanAsync(Alert alert, NotificationKind notificationKind, int sequence, DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    if (await notificationDeliveryRepository.ExistsAsync(alert.Id, notificationKind, sequence, cancellationToken)) return PlanResult.Empty;
    var alertRecipients = await emergencyContactRepository.GetAlertRecipientsAsync(alert.TripId, alert.UserId, cancellationToken);
    if (alertRecipients.Count == 0) return PlanResult.Empty;

    var existingAcks = (await alertAckRepository.ListByAlertAsync(alert.Id, cancellationToken)).ToList();
    var createdAcks = new List<AlertAck>();
    if (notificationKind != NotificationKind.Closed)
      foreach (var recipient in alertRecipients.Where(recipient => existingAcks.All(alertAck => alertAck.ContactId != recipient.ContactId)))
        createdAcks.Add(AlertAck.Create(alert.Id, recipient.ContactId, TokenGenerator.NewToken(), currentTime.AddHours(alertOptions.Value.AckLinkHours)));
    if (createdAcks.Count > 0) await alertAckRepository.AddRangeAsync(createdAcks, cancellationToken);

    var acknowledgedContactIds = existingAcks.Where(alertAck => alertAck.IsAcked).Select(alertAck => alertAck.ContactId).ToHashSet();
    var plannedDeliveries = new List<NotificationDelivery>();
    foreach (var recipient in alertRecipients.Where(recipient => notificationKind != NotificationKind.Repeat || !acknowledgedContactIds.Contains(recipient.ContactId)))
    {
      plannedDeliveries.Add(Row(alert, recipient.ContactId, DeliveryChannel.Sms, notificationKind, sequence, recipient.Phone, currentTime));
      if (!string.IsNullOrEmpty(recipient.LinkedFcmToken)) plannedDeliveries.Add(Row(alert, recipient.ContactId, DeliveryChannel.Push, notificationKind, sequence, recipient.Phone, currentTime));
    }
    await notificationDeliveryRepository.AddRangeAsync(plannedDeliveries, cancellationToken);
    return new PlanResult(plannedDeliveries, createdAcks);
  }

  public async Task<bool> AllRecipientsAckedAsync(Alert alert, CancellationToken cancellationToken)
  {
    var alertRecipients = await emergencyContactRepository.GetAlertRecipientsAsync(alert.TripId, alert.UserId, cancellationToken);
    if (alertRecipients.Count == 0) return false;
    var acknowledgedContactIds = (await alertAckRepository.ListByAlertAsync(alert.Id, cancellationToken)).Where(alertAck => alertAck.IsAcked).Select(alertAck => alertAck.ContactId).ToHashSet();
    return alertRecipients.All(recipient => acknowledgedContactIds.Contains(recipient.ContactId));
  }

  private NotificationDelivery Row(Alert alert, Guid contactId, DeliveryChannel deliveryChannel, NotificationKind notificationKind, int sequence, string phoneNumber, DateTimeOffset currentTime)
  {
    var delivery = NotificationDelivery.Queue(alert.Id, contactId, deliveryChannel, notificationKind, sequence, currentTime);
    if (!simulationGate.AllowsSend(alert, phoneNumber)) delivery.Skip("dry-run", currentTime);
    return delivery;
  }
}
