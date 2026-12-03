using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Domain.Alerts;

namespace RoadMate.Application.Alerts.Implements;

/// <summary>
/// At-least-once delivery with per-row retry (15 s / 30 s / 60 s, then Failed). A crash mid-send leaves the row Processing;
/// after the lease it is re-claimed. Rows of closed alerts are abandoned instead of sent (except the "safe" notice itself).
/// </summary>
public class OutboxProcessor(INotificationDeliveryRepository notificationDeliveryRepository, IEnumerable<INotificationChannel> notificationChannels, IDeliveryMessageBuilder deliveryMessageBuilder,
  IUnitOfWork unitOfWork, IOptions<AlertOptions> alertOptions, TimeProvider timeProvider, ILogger<OutboxProcessor> logger) : IOutboxProcessor
{
  public async Task<int> ProcessBatchAsync(string workerId, CancellationToken cancellationToken)
  {
    var settings = alertOptions.Value;
    var claimedDeliveries = await notificationDeliveryRepository.ClaimDueAsync(workerId, timeProvider.GetUtcNow(), TimeSpan.FromSeconds(settings.DeliveryLeaseSeconds), settings.DeliveryBatchSize, cancellationToken);
    foreach (var delivery in claimedDeliveries)
    {
      try { await HandleAsync(delivery, settings.Retry, cancellationToken); }
      catch (Exception exception) when (exception is not OperationCanceledException)
      {
        logger.LogError(exception, "Gửi thông báo {DeliveryId} lỗi không mong đợi", delivery.Id);
        unitOfWork.DiscardChanges();
        await MarkFailedAfterErrorAsync(delivery.Id, exception.Message, settings.Retry, cancellationToken);
      }
    }
    return claimedDeliveries.Count;
  }

  private async Task HandleAsync(NotificationDelivery delivery, DeliveryRetryPolicy retryPolicy, CancellationToken cancellationToken)
  {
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
    if (notificationMessage is null || notificationChannel is null) { delivery.Abandon("no-recipient", currentTime); await unitOfWork.SaveChangesAsync(cancellationToken); return; }

    var sendResult = await notificationChannel.SendAsync(notificationMessage, cancellationToken);
    if (sendResult.IsSuccess)
    {
      delivery.MarkSent(sendResult.Value, timeProvider.GetUtcNow());
      if (delivery.Kind != NotificationKind.Closed) deliveryContext.Alert.MarkDelivered(timeProvider.GetUtcNow());
    }
    else delivery.MarkFailed(sendResult.Error.Message, timeProvider.GetUtcNow(), retryPolicy);
    await unitOfWork.SaveChangesAsync(cancellationToken);
  }

  private async Task MarkFailedAfterErrorAsync(Guid deliveryId, string errorMessage, DeliveryRetryPolicy retryPolicy, CancellationToken cancellationToken)
  {
    // After DiscardChanges the lease is still in the database; the row will be re-claimed when it expires, so recording is best-effort.
    logger.LogWarning("Lượt gửi {DeliveryId} sẽ được thử lại khi hết hạn khoá: {Error}", deliveryId, errorMessage);
    await Task.CompletedTask;
  }
}
