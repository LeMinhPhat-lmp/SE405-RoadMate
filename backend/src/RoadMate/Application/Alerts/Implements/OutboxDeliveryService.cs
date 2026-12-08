using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Domain.Alerts;

namespace RoadMate.Application.Alerts.Implements;

public sealed class OutboxDeliveryService(
  INotificationDeliveryRepository notificationDeliveryRepository,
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

    var sendResult = await notificationChannel.SendAsync(notificationMessage, cancellationToken);
    if (sendResult.IsSuccess)
    {
      delivery.MarkSent(sendResult.Value, timeProvider.GetUtcNow());
      if (delivery.Kind != NotificationKind.Closed) deliveryContext.Alert.MarkDelivered(timeProvider.GetUtcNow());
    }
    else
    {
      delivery.MarkFailed(sendResult.Error.Message, timeProvider.GetUtcNow(), alertOptions.Value.Retry);
    }

    await unitOfWork.SaveChangesAsync(cancellationToken);
  }

  public async Task MarkFailedAfterErrorAsync(Guid deliveryId, string errorMessage, CancellationToken cancellationToken)
  {
    var delivery = await notificationDeliveryRepository.GetByIdAsync(deliveryId, shouldTrackChanges: true, cancellationToken);
    if (delivery is null || delivery.Status != DeliveryStatus.Processing) return;

    delivery.MarkFailed(string.IsNullOrWhiteSpace(errorMessage) ? "Unexpected delivery error." : errorMessage, timeProvider.GetUtcNow(), alertOptions.Value.Retry);
    await unitOfWork.SaveChangesAsync(cancellationToken);
  }
}
