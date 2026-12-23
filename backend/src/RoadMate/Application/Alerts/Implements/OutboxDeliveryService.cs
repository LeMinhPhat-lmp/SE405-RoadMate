using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Common;
using RoadMate.Domain.Alerts;

namespace RoadMate.Application.Alerts.Implements;

public sealed class OutboxDeliveryService(
  INotificationDeliveryRepository notificationDeliveryRepository,
  IAlertDeliveryReconciler alertDeliveryReconciler,
  IEnumerable<INotificationChannel> notificationChannels,
  IDeliveryMessageBuilder deliveryMessageBuilder,
  IUnitOfWork unitOfWork,
  IOptions<AlertOptions> alertOptions,
  TimeProvider timeProvider) : IOutboxDeliveryService
{
  public async Task ProcessOneAsync(Guid deliveryId, CancellationToken cancellationToken)
  {
    var delivery = await notificationDeliveryRepository.GetByIdAsync(deliveryId, shouldTrackChanges: true, cancellationToken);
    if (delivery is null || delivery.Status != DeliveryStatus.Processing) return;

    var currentTime = timeProvider.GetUtcNow();
    var deliveryContext = await notificationDeliveryRepository.LoadContextAsync(delivery, cancellationToken);
    if (deliveryContext is null || (delivery.Kind != NotificationKind.Closed && !deliveryContext.Alert.IsOpen))
    {
      delivery.Abandon(deliveryContext is null ? "context-missing" : "alert-closed", currentTime);
      await unitOfWork.SaveChangesAsync(cancellationToken);
      return;
    }

    var notificationMessage = await deliveryMessageBuilder.BuildAsync(delivery, deliveryContext, cancellationToken);
    var notificationChannel = notificationChannels.FirstOrDefault(channel => channel.Channel == delivery.Channel);
    if (notificationMessage is null || notificationChannel is null)
    {
      delivery.Abandon("no-recipient", currentTime);
      await unitOfWork.SaveChangesAsync(cancellationToken);
      return;
    }

    // ACK may arrive after planning, including while a failed reminder is waiting for retry.
    if (delivery.Kind == NotificationKind.Repeat &&
        await notificationDeliveryRepository.IsAcknowledgedAsync(delivery, cancellationToken))
    {
      delivery.Abandon("contact-acknowledged", timeProvider.GetUtcNow());
      await unitOfWork.SaveChangesAsync(cancellationToken);
      return;
    }

    var sendResult = await notificationChannel.SendAsync(notificationMessage, cancellationToken);
    var completedAt = timeProvider.GetUtcNow();
    if (sendResult.IsSuccess)
    {
      await PersistSentAsync(deliveryId, delivery, sendResult.Value, completedAt, cancellationToken);
      return;
    }

    if (sendResult.Error.Code == "PUSH_TOKEN_INVALID")
    {
      delivery.MarkPermanentlyFailed(sendResult.Error.Message);
      await unitOfWork.SaveChangesAsync(cancellationToken);
      await alertDeliveryReconciler.ClearDeadPushTokenAsync(notificationMessage.Recipient, cancellationToken);
      return;
    }

    delivery.MarkFailed(sendResult.Error.Message, completedAt, alertOptions.Value.Retry);
    await unitOfWork.SaveChangesAsync(cancellationToken);
  }

  private async Task PersistSentAsync(Guid deliveryId, NotificationDelivery initialDelivery, string providerMessageId, DateTimeOffset completedAt, CancellationToken cancellationToken)
  {
    var currentDelivery = initialDelivery;
    for (var attempt = 1; ; attempt++)
    {
      try
      {
        currentDelivery.MarkSent(providerMessageId, completedAt);
        if (currentDelivery.Kind != NotificationKind.Closed)
        {
          await alertDeliveryReconciler.ReconcileDeliveredAsync(currentDelivery.AlertId, completedAt, cancellationToken);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return;
      }
      catch (ConcurrencyConflictException) when (attempt < 3)
      {
        unitOfWork.DiscardChanges();
        var reloaded = await notificationDeliveryRepository.GetByIdAsync(deliveryId, shouldTrackChanges: true, cancellationToken);
        if (reloaded is null || reloaded.Status != DeliveryStatus.Processing) return;
        currentDelivery = reloaded;
      }
    }
  }

  public async Task MarkFailedAfterErrorAsync(Guid deliveryId, string errorMessage, CancellationToken cancellationToken)
  {
    var delivery = await notificationDeliveryRepository.GetByIdAsync(deliveryId, shouldTrackChanges: true, cancellationToken);
    if (delivery is null || delivery.Status != DeliveryStatus.Processing) return;

    delivery.MarkFailed(string.IsNullOrWhiteSpace(errorMessage) ? "Unexpected delivery error." : errorMessage, timeProvider.GetUtcNow(), alertOptions.Value.Retry);
    await unitOfWork.SaveChangesAsync(cancellationToken);
  }
}
